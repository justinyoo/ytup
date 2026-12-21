import assert from 'node:assert/strict';
import { readFile, readdir, stat } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { SITE_BASE } from '../src/config/locales.js';
import { sidebar } from '../src/config/sidebar.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const websiteRoot = path.resolve(__dirname, '..');
const repoRoot = path.resolve(websiteRoot, '..');
const distDir = path.resolve(websiteRoot, 'dist');

async function exists(filePath) {
  try {
    await stat(filePath);
    return true;
  } catch {
    return false;
  }
}

async function collectHtmlFiles(dir) {
  const entries = await readdir(dir, { withFileTypes: true });
  const files = [];
  for (const entry of entries) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      files.push(...(await collectHtmlFiles(full)));
    } else if (entry.isFile() && entry.name.endsWith('.html')) {
      files.push(full);
    }
  }
  return files.sort();
}

function extractIds(html) {
  const ids = new Set();
  for (const match of html.matchAll(/\bid="([^"]+)"/g)) {
    ids.add(match[1]);
  }
  return ids;
}

const errors = [];

// 1. Verify expected routes (home + all 15 Diataxis docs pages + 4 section redirects)
const expectedSlugs = sidebar.flatMap((group) => group.items.map((item) => item.slug));
const expectedHtmlRelPaths = ['index.html', ...expectedSlugs.map((slug) => `${slug}/index.html`)];

for (const rel of expectedHtmlRelPaths) {
  const full = path.join(distDir, rel);
  if (!(await exists(full))) {
    errors.push(`Missing expected page: dist/${rel}`);
  }
}

const expectedSectionRedirects = sidebar.map((group) => {
  const firstSlug = group.items[0].slug;
  const section = firstSlug.split('/')[0];
  return {
    rel: `${section}/index.html`,
    target: `${SITE_BASE.replace(/\/+$/, '')}/${firstSlug}/`,
  };
});

for (const { rel, target } of expectedSectionRedirects) {
  const full = path.join(distDir, rel);
  if (!(await exists(full))) {
    errors.push(`Missing section redirect page: dist/${rel}`);
  } else {
    const html = await readFile(full, 'utf8');
    if (!html.includes(`url=${target}`)) {
      errors.push(`Section redirect dist/${rel} does not target '${target}'`);
    }
  }
}

// 2. Verify hosted JSON Schema byte-for-byte parity with repo SSOT
const sourceSchema = await readFile(path.join(repoRoot, 'schemas/ytup.schema.json'));
const builtSchemaPath = path.join(distDir, 'schemas/ytup.schema.json');
if (!(await exists(builtSchemaPath))) {
  errors.push('Missing hosted schema: dist/schemas/ytup.schema.json');
} else {
  const builtSchema = await readFile(builtSchemaPath);
  if (!sourceSchema.equals(builtSchema)) {
    errors.push('Hosted schema dist/schemas/ytup.schema.json drifted from schemas/ytup.schema.json');
  }
}

// 3. Verify starlight-llms-txt outputs
const expectedLlmsFiles = [
  'llms.txt',
  'llms-full.txt',
  'llms-small.txt',
  '_llms-txt/getting-started--guides.txt',
  '_llms-txt/cli-reference--schema.txt',
  '_llms-txt/architecture--security.txt',
];
for (const rel of expectedLlmsFiles) {
  const full = path.join(distDir, rel);
  if (!(await exists(full))) {
    errors.push(`Missing llms-txt output: dist/${rel}`);
  } else {
    const content = await readFile(full, 'utf8');
    if (content.trim().length < 50) {
      errors.push(`Unexpectedly empty llms-txt output: dist/${rel}`);
    }
  }
}

// 4. Inspect all HTML files: Light-only, single H1, locale-scoped fonts, and internal link + anchor integrity
const htmlFiles = await collectHtmlFiles(distDir);
const idCache = new Map();
const htmlCache = new Map();

for (const file of htmlFiles) {
  const html = await readFile(file, 'utf8');
  htmlCache.set(file, html);
  idCache.set(file, extractIds(html));
}

const basePrefix = `${SITE_BASE.replace(/\/+$/, '')}/`;

for (const file of htmlFiles) {
  const rel = path.relative(distDir, file);
  const html = htmlCache.get(file);

  // Skip Starlight page chrome checks for static redirect stub HTML files
  if (html.includes('http-equiv="refresh"')) {
    continue;
  }

  // Light-only checks
  if (!html.includes("document.documentElement.dataset.theme = 'light'")) {
    errors.push(`${rel}: missing Light-only ThemeProvider script`);
  }
  if (html.includes('<starlight-theme-select')) {
    errors.push(`${rel}: unexpectedly rendered <starlight-theme-select> in Light-only mode`);
  }

  // Global llms.txt discovery in <head> and site footer
  if (!html.includes(`rel="alternate" type="text/plain"`) || !html.includes(`href="${basePrefix}llms.txt"`)) {
    errors.push(`${rel}: missing <link rel="alternate"> or footer reference to ${basePrefix}llms.txt`);
  }
  if (!html.includes('class="ytup-site-footer')) {
    errors.push(`${rel}: missing global .ytup-site-footer`);
  }

  // Single <h1> inside <main>
  const mainMatch = html.match(/<main\b[^>]*>([\s\S]*?)<\/main>/);
  if (mainMatch) {
    const h1Count = (mainMatch[1].match(/<h1\b/g) ?? []).length;
    if (h1Count !== 1) {
      errors.push(`${rel}: expected exactly 1 <h1> in <main>, found ${h1Count}`);
    }
  }

  // Locale-scoped webfont check: English pages must NOT load Korean font stylesheets
  if (/<html\b[^>]*\blang="en"/.test(html)) {
    if (!html.includes('Space+Grotesk') || !html.includes('IBM+Plex+Sans') || !html.includes('JetBrains+Mono')) {
      errors.push(`${rel}: missing base Latin Google Fonts stylesheet link`);
    }
    for (const koFont of ['42dot+Sans', 'IBM+Plex+Sans+KR', 'Nanum+Gothic+Coding']) {
      if (html.includes(koFont)) {
        errors.push(`${rel}: English page must not load Korean webfont '${koFont}'`);
      }
    }
  }

  // Internal link and fragment anchor integrity
  for (const match of html.matchAll(/\bhref="([^"]+)"/g)) {
    const rawHref = match[1].replace(/&amp;/g, '&');
    if (/^(?:\.\.?\/|[^/:?#]+\.md(?:$|[?#]))/.test(rawHref)) {
      errors.push(`${rel}: unrewritten relative link '${rawHref}'`);
      continue;
    }
    if (
      !rawHref.startsWith(basePrefix) ||
      rawHref.startsWith('//') ||
      rawHref.includes('pagefind')
    ) {
      continue;
    }

    const hashIndex = rawHref.indexOf('#');
    const pathPart = hashIndex >= 0 ? rawHref.slice(0, hashIndex) : rawHref;
    const fragment = hashIndex >= 0 ? decodeURIComponent(rawHref.slice(hashIndex + 1)) : '';
    const subPath = pathPart.slice(basePrefix.length);

    let resolvedFile;
    if (subPath === '' || subPath.endsWith('/')) {
      resolvedFile = path.join(distDir, subPath, 'index.html');
    } else {
      const direct = path.join(distDir, subPath);
      const asDir = path.join(distDir, subPath, 'index.html');
      resolvedFile = (await exists(direct)) ? direct : asDir;
    }

    if (!(await exists(resolvedFile))) {
      errors.push(`${rel}: broken internal link '${rawHref}' (missing ${path.relative(distDir, resolvedFile)})`);
      continue;
    }

    if (fragment && resolvedFile.endsWith('.html')) {
      const targetIds = idCache.get(resolvedFile);
      if (targetIds && !targetIds.has(fragment)) {
        errors.push(`${rel}: broken heading anchor '${rawHref}' (#${fragment} not found in ${path.relative(distDir, resolvedFile)})`);
      }
    }
  }
}

// 5. Verify native Starlight Aside & heading autolinks rendered from portable docs/
for (const asidePage of ['getting-started/quickstart/index.html', 'guides/ai-agent-skills/index.html']) {
  const html = htmlCache.get(path.join(distDir, asidePage)) ?? '';
  if (!html.includes('starlight-aside--note')) {
    errors.push(`${asidePage}: expected rendered Starlight note aside`);
  }
  if (!html.includes('sl-anchor-link')) {
    errors.push(`${asidePage}: expected rendered Starlight heading anchor links`);
  }
}

// 6. Verify synced install & shell tabs rendered on portable docs/ pages
const quickstartHtml = htmlCache.get(path.join(distDir, 'getting-started/quickstart/index.html')) ?? '';
if (!quickstartHtml.includes('<ytup-tabs data-sync-key="install">')) {
  errors.push('getting-started/quickstart/index.html: expected synced install tabs');
}
for (const shellTabPage of [
  'getting-started/quickstart/index.html',
  'getting-started/installation/index.html',
  'guides/uploading/index.html',
  'guides/updating/index.html',
  'guides/automation/index.html',
  'guides/localizations/index.html',
  'guides/profiles-and-defaults/index.html',
  'architecture/overview/index.html',
]) {
  const html = htmlCache.get(path.join(distDir, shellTabPage)) ?? '';
  if (!html.includes('<ytup-tabs data-sync-key="shell">')) {
    errors.push(`${shellTabPage}: expected synced Bash / zsh + PowerShell tabs`);
  }
}

// 7. Verify Mermaid diagrams on architecture/overview are extracted as renderable containers (not raw code blocks)
const archOverviewHtml = htmlCache.get(path.join(distDir, 'architecture/overview/index.html')) ?? '';
const mermaidMatches = archOverviewHtml.match(/class="ytup-mermaid"/g) ?? [];
if (mermaidMatches.length < 2) {
  errors.push(`architecture/overview/index.html: expected at least 2 Mermaid diagram containers, found ${mermaidMatches.length}`);
}
if (archOverviewHtml.includes('data-language="mermaid"')) {
  errors.push('architecture/overview/index.html: Mermaid block was rendered as raw Expressive Code instead of diagram container');
}

// 8. Guard against SmartyPants mangling CLI flags (e.g. `--dry-run` -> `–dry-run`) on home page
const homeHtml = htmlCache.get(path.join(distDir, 'index.html')) ?? '';
if (homeHtml.includes('<code>–')) {
  errors.push('index.html: detected SmartyPants en-dash inside <code> CLI flag');
}

assert.equal(
  errors.length,
  0,
  `Build verification failed with ${errors.length} issue(s):\n- ${errors.join('\n- ')}`,
);

console.log(
  `Verified ${expectedHtmlRelPaths.length} site routes, ${htmlFiles.length} HTML files, hosted schema parity, ${expectedLlmsFiles.length} llms-txt outputs, Light-only theme, locale-scoped fonts, and internal anchors.`,
);
