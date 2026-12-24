import assert from 'node:assert/strict';
import { readFile, readdir, stat } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  ENABLED_LOCALES,
  KNOWN_LOCALES,
  SITE_BASE,
  getLocalePrefixForLang,
  getPrimaryLang,
  getUiStringsForLang,
} from '../src/config/locales.js';
import { sidebar } from '../src/config/sidebar.js';
import { hasActiveAnalytics, resolveAnalyticsConfig } from '../src/lib/analytics.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const websiteRoot = path.resolve(__dirname, '..');
const repoRoot = path.resolve(websiteRoot, '..');
const distDir = path.resolve(websiteRoot, 'dist');
const analyticsConfig = resolveAnalyticsConfig(process.env);
const { gaMeasurementId, clarityProjectId } = analyticsConfig;
const analyticsEnabled = hasActiveAnalytics(analyticsConfig);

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

function findHtmlAttributeUrlIndex(
  html,
  attrName,
  { protocol = 'https:', host, pathname, search = null },
) {
  let pattern;
  if (attrName === 'src') {
    pattern = /\bsrc="([^"]+)"/g;
  } else if (attrName === 'href') {
    pattern = /\bhref="([^"]+)"/g;
  } else {
    throw new Error(`Unsupported HTML attribute name: ${attrName}`);
  }

  for (const match of html.matchAll(pattern)) {
    const rawValue = match[1].replace(/&amp;/g, '&');
    let parsed;
    try {
      parsed = new URL(rawValue);
    } catch {
      continue;
    }
    if (
      parsed.protocol === protocol &&
      parsed.host === host &&
      parsed.pathname === pathname &&
      (search === null || parsed.search === search) &&
      !parsed.username &&
      !parsed.password
    ) {
      return match.index ?? -1;
    }
  }
  return -1;
}

function hasHtmlAttributeUrl(html, attrName, matcher) {
  return findHtmlAttributeUrlIndex(html, attrName, matcher) >= 0;
}

function hasQuotedUrl(html, { protocol = 'https:', host, pathname }) {
  for (const match of html.matchAll(/["'](https?:\/\/[^"'\\\s<>]+)["']/g)) {
    const rawValue = match[1].replace(/&amp;/g, '&');
    let parsed;
    try {
      parsed = new URL(rawValue);
    } catch {
      continue;
    }
    if (
      parsed.protocol === protocol &&
      parsed.host === host &&
      parsed.pathname === pathname &&
      !parsed.username &&
      !parsed.password
    ) {
      return true;
    }
  }
  return false;
}

const errors = [];
const cleanBase = SITE_BASE.replace(/\/+$/, '');

// 1. Verify expected routes across all enabled locales (home + privacy notice + 15 Diátaxis docs + 4 section redirects each)
const expectedSlugs = sidebar.flatMap((group) => group.items.map((item) => item.slug));
const expectedHtmlRelPaths = [];
const expectedSectionRedirects = [];

for (const locale of ENABLED_LOCALES) {
  const prefix = locale === 'root' ? '' : `${locale}/`;
  const urlPrefix = locale === 'root' ? '' : `/${locale}`;

  expectedHtmlRelPaths.push(
    `${prefix}index.html`,
    `${prefix}privacy/index.html`,
    ...expectedSlugs.map((slug) => `${prefix}${slug}/index.html`),
  );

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

// 2. Verify hosted JSON Schemas byte-for-byte parity with repo SSOT
for (const schemaFile of ['ytup.schema.json', 'ytup-playlist.schema.json']) {
  const sourceSchema = await readFile(path.join(repoRoot, 'schemas', schemaFile));
  const builtSchemaPath = path.join(distDir, 'schemas', schemaFile);
  if (!(await exists(builtSchemaPath))) {
    errors.push(`Missing hosted schema: dist/schemas/${schemaFile}`);
  } else {
    const builtSchema = await readFile(builtSchemaPath);
    if (!sourceSchema.equals(builtSchema)) {
      errors.push(`Hosted schema dist/schemas/${schemaFile} drifted from schemas/${schemaFile}`);
    }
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
    if (rel === 'llms-small.txt' && content.includes('ytup-analytics-consent')) {
      errors.push('dist/llms-small.txt should exclude the website Privacy Notice page');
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
  const langMatch = html.match(/<html\b[^>]*\blang="([^"]+)"/);
  const pageLang = langMatch?.[1] ?? 'en';
  const primaryLang = getPrimaryLang(pageLang);
  const pageUi = getUiStringsForLang(pageLang);
  const expectedPrivacyHref = `${cleanBase}${getLocalePrefixForLang(pageLang)}/privacy/`;

  if (!html.includes(`rel="alternate" type="text/plain"`) || !html.includes(`href="${basePrefix}llms.txt"`)) {
    errors.push(`${rel}: missing <link rel="alternate"> or footer reference to ${basePrefix}llms.txt`);
  }
  if (!html.includes('class="ytup-site-footer')) {
    errors.push(`${rel}: missing global .ytup-site-footer`);
  }
  if (!html.includes(`href="${expectedPrivacyHref}"`)) {
    errors.push(`${rel}: missing footer Privacy Notice link '${expectedPrivacyHref}'`);
  }

  // Analytics & consent parity with build-time environment variables (prevents accidental leak into local/PR builds)
  if (gaMeasurementId) {
    const consentDefaultToken =
      "gtag('consent', 'default', { analytics_storage: 'denied', ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied' })";
    const configToken = `gtag('config', "${gaMeasurementId}")`;
    const consentDefaultIdx = html.indexOf(consentDefaultToken);
    const configIdx = html.indexOf(configToken);
    const gtagSrcIdx = findHtmlAttributeUrlIndex(html, 'src', {
      host: 'www.googletagmanager.com',
      pathname: '/gtag/js',
      search: `?id=${encodeURIComponent(gaMeasurementId)}`,
    });

    if (consentDefaultIdx < 0 || configIdx < 0 || gtagSrcIdx < 0) {
      errors.push(`${rel}: missing expected GA4 Consent Mode v2 snippet for '${gaMeasurementId}'`);
    } else {
      if (consentDefaultIdx > configIdx) {
        errors.push(`${rel}: GA4 Consent Mode v2 default-denied must appear before gtag('config', ...)`);
      }
      if (consentDefaultIdx > gtagSrcIdx) {
        errors.push(`${rel}: GA4 Consent Mode v2 default-denied must appear before gtag/js script tag`);
      }
    }
  } else if (
    hasHtmlAttributeUrl(html, 'src', {
      host: 'www.googletagmanager.com',
      pathname: '/gtag/js',
    })
  ) {
    errors.push(`${rel}: unexpectedly emitted GA4 script without PUBLIC_GA_MEASUREMENT_ID`);
  }

  if (clarityProjectId) {
    if (
      !hasQuotedUrl(html, { host: 'www.clarity.ms', pathname: '/tag/' }) ||
      !html.includes(`"${clarityProjectId}"`) ||
      !html.includes("window.clarity('consentv2'")
    ) {
      errors.push(`${rel}: missing expected deferred Microsoft Clarity Consent API v2 snippet for '${clarityProjectId}'`);
    }
    if (hasHtmlAttributeUrl(html, 'href', { host: 'www.clarity.ms', pathname: '/' })) {
      errors.push(`${rel}: must not emit unconditional preconnect to clarity.ms before opt-in consent`);
    }
  } else if (hasQuotedUrl(html, { host: 'www.clarity.ms', pathname: '/tag/' })) {
    errors.push(`${rel}: unexpectedly emitted Microsoft Clarity script without PUBLIC_CLARITY_PROJECT_ID`);
  }

  if (analyticsEnabled) {
    if (
      !html.includes('data-ytup-consent-banner') ||
      !html.includes('data-ytup-consent-action="granted"') ||
      !html.includes('data-ytup-consent-action="denied"') ||
      !html.includes('data-ytup-open-consent') ||
      !html.includes('window.__ytupConsent')
    ) {
      errors.push(`${rel}: missing expected consent banner or Cookie Settings controls when analytics are active`);
    }
    if (!html.includes(pageUi.cookieSettings) || !html.includes(pageUi.consentAccept) || !html.includes(pageUi.consentDecline)) {
      errors.push(`${rel}: missing localized consent UI strings for lang '${pageLang}'`);
    }
  } else {
    if (
      html.includes('data-ytup-consent-banner') ||
      html.includes('window.__ytupConsent') ||
      html.includes('data-ytup-open-consent')
    ) {
      errors.push(`${rel}: unexpectedly emitted consent banner or Cookie Settings controls without analytics env vars`);
    }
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

  // Guard against SmartyPants mangling CLI flags (e.g. `--dry-run` -> `–dry-run`) and verify package badges on home page
  const homeRel = `${prefix}index.html`;
  const homeHtml = htmlCache.get(path.join(distDir, homeRel)) ?? '';
  if (homeHtml.includes('<code>–')) {
    errors.push(`${homeRel}: detected SmartyPants en-dash inside <code> CLI flag`);
  }
  if (
    !hasHtmlAttributeUrl(homeHtml, 'src', {
      host: 'img.shields.io',
      pathname: '/npm/v/%40ytup%2Fcli',
    }) ||
    !hasHtmlAttributeUrl(homeHtml, 'src', {
      host: 'img.shields.io',
      pathname: '/nuget/v/ytup',
    })
  ) {
    errors.push(`${homeRel}: missing expected npm / NuGet shields.io package badges`);
  }
  if (
    !hasHtmlAttributeUrl(homeHtml, 'src', {
      host: 'img.shields.io',
      pathname: '/github/stars/justinyoo/ytup',
    }) ||
    !hasHtmlAttributeUrl(homeHtml, 'href', {
      host: 'github.com',
      pathname: '/sponsors/justinyoo',
    })
  ) {
    errors.push(`${homeRel}: missing expected GitHub stars / Sponsors badges`);
  }
  if (
    !homeHtml.includes('popovertarget="starlight__sidebar"') ||
    !homeHtml.includes('id="starlight__sidebar"')
  ) {
    errors.push(`${homeRel}: missing mobile hamburger menu toggle / sidebar drawer on splash home page`);
  } else {
    const mobileDrawerMatch = homeHtml.match(
      /<ytup-mobile-sidebar-pane\b[^>]*id="starlight__sidebar"[^>]*>([\s\S]*?)<\/ytup-mobile-sidebar-pane>/,
    );
    if (!mobileDrawerMatch || /<details\b[^>]*\bopen\b/.test(mobileDrawerMatch[1])) {
      errors.push(`${homeRel}: splash mobile drawer sidebar sections should start collapsed by default`);
    }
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
