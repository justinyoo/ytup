// @ts-check

/**
 * Single source of truth for site locales and locale-scoped webfont loading.
 *
 * For #20, only 'root' (English) is enabled so the language switcher stays hidden until #24 adds
 * Korean translations under docs/ko/. Enabling Korean in #24 requires adding 'ko' to ENABLED_LOCALES.
 */

export const REPO_GITHUB_URL = 'https://github.com/justinyoo/ytup';
export const SITE_URL = 'https://justinyoo.github.io';
export const SITE_BASE = '/ytup';

/** @type {ReadonlyArray<'root' | 'ko'>} */
export const ENABLED_LOCALES = ['root'];

/**
 * Known locale metadata. Adding a new locale in #24 (or later) registers its Starlight label,
 * BCP-47 lang attribute, and optional conditional webfont stylesheet here.
 *
 * @type {Record<string, { label: string; lang: string; dir?: 'ltr' | 'rtl' }>}
 */
export const KNOWN_LOCALES = {
  root: { label: 'English', lang: 'en' },
  ko: { label: '한국어', lang: 'ko' },
};

/** Latin base webfonts loaded for all locales (EN heading/body/code). */
export const BASE_FONT_STYLESHEET =
  'https://fonts.googleapis.com/css2?family=IBM+Plex+Sans:wght@400;500;600;700&family=JetBrains+Mono:wght@400;500;600&family=Space+Grotesk:wght@600;700&display=swap';

/**
 * Additional locale-specific webfont stylesheets loaded ONLY on pages matching that language.
 * Keeps English pages free of CJK font stylesheet requests while giving localized pages matched typography.
 *
 * @type {Record<string, string>}
 */
export const LOCALE_FONT_STYLESHEETS = {
  ko: 'https://fonts.googleapis.com/css2?family=42dot+Sans:wght@700;800&family=IBM+Plex+Sans+KR:wght@400;500;600;700&family=Nanum+Gothic+Coding:wght@400;700&display=swap',
};

/**
 * Returns the exact list of Google Fonts stylesheet URLs required for a page's BCP-47 language tag.
 *
 * @param {string | undefined} lang
 * @returns {string[]}
 */
export function getFontStylesheetsForLang(lang) {
  const normalized = (lang ?? 'en').trim().toLowerCase().split('-')[0];
  const localeSheet = LOCALE_FONT_STYLESHEETS[normalized];
  return localeSheet ? [BASE_FONT_STYLESHEET, localeSheet] : [BASE_FONT_STYLESHEET];
}

/**
 * Returns Starlight's `locales` config object.
 * Returns `undefined` when only 'root' is enabled so Starlight omits the language switcher cleanly
 * while still serving English at root; returns full locale map once a second locale is added in #24.
 *
 * @returns {Record<string, { label: string; lang: string; dir?: 'ltr' | 'rtl' }> | undefined}
 */
export function buildStarlightLocales() {
  if (ENABLED_LOCALES.length <= 1) {
    return undefined;
  }

  /** @type {Record<string, { label: string; lang: string; dir?: 'ltr' | 'rtl' }>} */
  const locales = {};
  for (const key of ENABLED_LOCALES) {
    const meta = KNOWN_LOCALES[key];
    if (meta) {
      locales[key] = meta;
    }
  }
  return locales;
}

/**
 * Checks whether a directory name directly under `docs/` is a known non-root locale folder.
 *
 * @param {string} segment
 * @returns {boolean}
 */
export function isKnownSubLocale(segment) {
  return segment !== 'root' && Object.prototype.hasOwnProperty.call(KNOWN_LOCALES, segment);
}

/**
 * Checks whether a non-root locale folder under `docs/` is currently enabled for site generation.
 *
 * @param {string} segment
 * @returns {boolean}
 */
export function isEnabledSubLocale(segment) {
  return segment !== 'root' && /** @type {readonly string[]} */ (ENABLED_LOCALES).includes(segment);
}
