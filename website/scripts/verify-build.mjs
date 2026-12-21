import assert from 'node:assert/strict';
import { readFile, readdir, stat } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { ENABLED_LOCALES, KNOWN_LOCALES, SITE_BASE, getPrimaryLang } from '../src/config/locales.js';
import { sidebar } from '../src/config/sidebar.js';
import { resolveAnalyticsConfig } from '../src/lib/analytics.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const websiteRoot = path.resolve(__dirname, '..');
const repoRoot = path.resolve(websiteRoot, '..');
const distDir = path.resolve(websiteRoot, 'dist');
const { gaMeasurementId, clarityProjectId } = resolveAnalyticsConfig(process.env);

const LOCALE_FONT_TOKENS = {
  ko: ['42dot+Sans', 'IBM+Plex+Sans+KR', 'Nanum+Gothic+Coding'],
  ja: ['LINE+Seed+JP', 'IBM+Plex+Sans+JP', 'M+PLUS+1+Code'],
  zh: ['Noto+Sans+SC'],
};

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
const cleanBase = SITE_BASE.replace(/\/+$/, '');

// 1. Verify expected routes across all enabled locales (home + 15 Diátaxis docs + 4 section redirects each)
const expectedSlugs = sidebar.flatMap((group) => group.items.map((item) => item.slug));
const expectedHtmlRelPaths = [];
const expectedSectionRedirects = [];

for (const locale of ENABLED_LOCALES) {
  const prefix = locale === 'root' ? '' : `${locale}/`;
  const urlPrefix = locale === 'root' ? '' : `/${locale}`;

  expectedHtmlRelPaths.push(`${prefix}index.html`, ...expectedSlugs.map((slug) => `${prefix}${slug}/index.html`));

  for (const group of sidebar) {
    const firstSlug = group.items[0].slug;
    const section = firstSlug.split('/')[0];
    expectedSectionRedirects.push({
      rel: `${prefix}${section}/index.html`,
      target: `${cleanBase}${urlPrefix}/${firstSlug}/`,
    });
  }
}

for (const rel of expectedHtmlRelPaths) {
  const full = path.join(distDir, rel);
  if (!(await exists(full))) {
    errors.push(`Missing expected page: dist/${rel}`);
  }
}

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

// 3. Verify starlight-llms-txt outputs (canonical English default locale)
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

const basePrefix = `${cleanBase}/`;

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

  // Analytics script parity with build-time environment variables (prevents accidental leak into local/PR builds)
  if (gaMeasurementId) {
    if (
      !html.includes(`https://www.googletagmanager.com/gtag/js?id=${gaMeasurementId}`) ||
      !html.includes(`gtag('config', "${gaMeasurementId}")`)
    ) {
      errors.push(`${rel}: missing expected GA4 snippet for '${gaMeasurementId}'`);
    }
  } else if (html.includes('googletagmanager.com/gtag/js')) {
    errors.push(`${rel}: unexpectedly emitted GA4 script without PUBLIC_GA_MEASUREMENT_ID`);
  }

  if (clarityProjectId) {
    if (!html.includes('https://www.clarity.ms/tag/') || !html.includes(`"${clarityProjectId}"`)) {
      errors.push(`${rel}: missing expected Microsoft Clarity snippet for '${clarityProjectId}'`);
    }
  } else if (html.includes('clarity.ms/tag/')) {
    errors.push(`${rel}: unexpectedly emitted Microsoft Clarity script without PUBLIC_CLARITY_PROJECT_ID`);
  }

  // Single <h1> inside <main>
  const mainMatch = html.match(/<main\b[^>]*>([\s\S]*?)<\/main>/);
  if (mainMatch) {
    const h1Count = (mainMatch[1].match(/<h1\b/g) ?? []).length;
    if (h1Count !== 1) {
      errors.push(`${rel}: expected exactly 1 <h1> in <main>, found ${h1Count}`);
    }
  }

  // Locale-scoped webfont isolation check across all languages
  const langMatch = html.match(/<html\b[^>]*\blang="([^"]+)"/);
  const primaryLang = getPrimaryLang(langMatch?.[1]);
  if (!html.includes('Space+Grotesk') || !html.includes('IBM+Plex+Sans') || !html.includes('JetBrains+Mono')) {
    errors.push(`${rel}: missing base Latin Google Fonts stylesheet link`);
  }
  for (const [fontLang, tokens] of Object.entries(LOCALE_FONT_TOKENS)) {
    const shouldInclude = primaryLang === fontLang;
    for (const token of tokens) {
      const hasToken = html.includes(token);
      if (shouldInclude && !hasToken) {
        errors.push(`${rel}: expected locale '${primaryLang}' webfont '${token}'`);
      } else if (!shouldInclude && hasToken) {
        errors.push(`${rel}: locale '${primaryLang}' page must not load '${fontLang}' webfont '${token}'`);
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

// 5–8. Verify Asides, synced tabs, Mermaid containers, localized sidebar labels, and SmartyPants guard across every enabled locale
const shellTabSlugs = [
  'getting-started/quickstart',
  'getting-started/installation',
  'guides/uploading',
  'guides/updating',
  'guides/automation',
  'guides/localizations',
  'guides/profiles-and-defaults',
  'architecture/overview',
];

for (const locale of ENABLED_LOCALES) {
  const prefix = locale === 'root' ? '' : `${locale}/`;

  // Starlight Aside & heading autolinks
  for (const asideSlug of ['getting-started/quickstart', 'guides/ai-agent-skills']) {
    const rel = `${prefix}${asideSlug}/index.html`;
    const html = htmlCache.get(path.join(distDir, rel)) ?? '';
    if (!html.includes('starlight-aside--note')) {
      errors.push(`${rel}: expected rendered Starlight note aside`);
    }
    if (!html.includes('sl-anchor-link')) {
      errors.push(`${rel}: expected rendered Starlight heading anchor links`);
    }
  }

  // Synced install tabs
  const quickstartRel = `${prefix}getting-started/quickstart/index.html`;
  const quickstartHtml = htmlCache.get(path.join(distDir, quickstartRel)) ?? '';
  if (!quickstartHtml.includes('<ytup-tabs data-sync-key="install">')) {
    errors.push(`${quickstartRel}: expected synced install tabs`);
  }

  // Localized sidebar group labels for non-root locales (catches Starlight pickLang key mismatches)
  if (locale !== 'root') {
    const langTag = KNOWN_LOCALES[locale]?.lang;
    const expectedFirstGroup = langTag ? sidebar[0]?.translations?.[langTag] : undefined;
    if (expectedFirstGroup && !quickstartHtml.includes(expectedFirstGroup)) {
      errors.push(`${quickstartRel}: expected localized sidebar label '${expectedFirstGroup}' for lang '${langTag}'`);
    }
  }

  // Synced shell tabs
  for (const slug of shellTabSlugs) {
    const rel = `${prefix}${slug}/index.html`;
    const html = htmlCache.get(path.join(distDir, rel)) ?? '';
    if (!html.includes('<ytup-tabs data-sync-key="shell">')) {
      errors.push(`${rel}: expected synced Bash / zsh + PowerShell tabs`);
    }
  }

  // Mermaid diagrams extracted as renderable containers
  const archRel = `${prefix}architecture/overview/index.html`;
  const archHtml = htmlCache.get(path.join(distDir, archRel)) ?? '';
  const mermaidMatches = archHtml.match(/class="ytup-mermaid"/g) ?? [];
  if (mermaidMatches.length < 2) {
    errors.push(`${archRel}: expected at least 2 Mermaid diagram containers, found ${mermaidMatches.length}`);
  }
  if (archHtml.includes('data-language="mermaid"')) {
    errors.push(`${archRel}: Mermaid block was rendered as raw Expressive Code instead of diagram container`);
  }

  // Guard against SmartyPants mangling CLI flags (e.g. `--dry-run` -> `–dry-run`) on home page
  const homeRel = `${prefix}index.html`;
  const homeHtml = htmlCache.get(path.join(distDir, homeRel)) ?? '';
  if (homeHtml.includes('<code>–')) {
    errors.push(`${homeRel}: detected SmartyPants en-dash inside <code> CLI flag`);
  }
}

assert.equal(
  errors.length,
  0,
  `Build verification failed with ${errors.length} issue(s):\n- ${errors.join('\n- ')}`,
);

console.log(
  `Verified ${ENABLED_LOCALES.length} locale(s), ${expectedHtmlRelPaths.length} site routes, ${htmlFiles.length} HTML files, hosted schema parity, ${expectedLlmsFiles.length} llms-txt outputs, Light-only theme, locale-scoped fonts, and internal anchors.`,
);
