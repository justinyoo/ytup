// @ts-check

/**
 * Single source of truth for site locales, locale-scoped webfont loading, and UI chrome strings.
 */

export const REPO_GITHUB_URL = 'https://github.com/justinyoo/ytup';
export const SITE_URL = 'https://justinyoo.github.io';
export const SITE_BASE = '/ytup';

/** @type {ReadonlyArray<'es-es' | 'ja-jp' | 'ko-kr' | 'pt-br' | 'zh-cn'>} */
export const SUPPORTED_SUB_LOCALES = ['es-es', 'ja-jp', 'ko-kr', 'pt-br', 'zh-cn'];

/** @type {ReadonlyArray<'root' | 'es-es' | 'ja-jp' | 'ko-kr' | 'pt-br' | 'zh-cn'>} */
export const ENABLED_LOCALES = ['root', ...SUPPORTED_SUB_LOCALES];

/**
 * Known locale metadata. Keys match the lowercase hyphenated folder names under `docs/` and
 * `website/src/content/docs/`, while `lang` holds the canonical BCP-47 language tag used by
 * Starlight's UI chrome and sidebar `translations` lookup.
 *
 * @type {Record<string, { label: string; lang: string; dir?: 'ltr' | 'rtl' }>}
 */
export const KNOWN_LOCALES = {
  root: { label: 'English', lang: 'en' },
  'es-es': { label: 'Español', lang: 'es-ES' },
  'ja-jp': { label: '日本語', lang: 'ja-JP' },
  'ko-kr': { label: '한국어', lang: 'ko-KR' },
  'pt-br': { label: 'Português (Brasil)', lang: 'pt-BR' },
  'zh-cn': { label: '简体中文', lang: 'zh-CN' },
};

/**
 * Latin base webfonts loaded for all locales (EN/ES/PT heading/body/code).
 * Verified against Google Fonts CSS2 to include both `latin` and `latin-ext` subsets,
 * covering Spanish (`á, é, í, ó, ú, ü, ñ, ¿, ¡`) and Brazilian Portuguese (`ç, ã, õ, â, ê, ô`)
 * natively with zero extra font requests.
 */
export const BASE_FONT_STYLESHEET =
  'https://fonts.googleapis.com/css2?family=IBM+Plex+Sans:wght@400;500;600;700&family=JetBrains+Mono:wght@400;500;600&family=Space+Grotesk:wght@600;700&display=swap';

/**
 * Additional locale-specific webfont stylesheets loaded ONLY on pages matching that language.
 * Keeps Latin pages free of CJK font stylesheet requests while giving each CJK locale a
 * harmonized Swiss-Brutalist display/body/code font stack.
 *
 * @type {Record<string, string>}
 */
export const LOCALE_FONT_STYLESHEETS = {
  ko: 'https://fonts.googleapis.com/css2?family=42dot+Sans:wght@700;800&family=IBM+Plex+Sans+KR:wght@400;500;600;700&family=Nanum+Gothic+Coding:wght@400;700&display=swap',
  ja: 'https://fonts.googleapis.com/css2?family=IBM+Plex+Sans+JP:wght@400;500;600;700&family=LINE+Seed+JP:wght@700;800&family=M+PLUS+1+Code:wght@400;600;700&display=swap',
  zh: 'https://fonts.googleapis.com/css2?family=Noto+Sans+SC:wght@400;500;600;700;800&display=swap',
};

/**
 * Localized UI strings for custom site chrome (accordions, footer notice, and outdated-doc banner).
 *
 * @type {Record<string, {
 *   expandAll: string;
 *   collapseAll: string;
 *   legalNotice: string;
 *   outdatedTitle: string;
 *   outdatedBody: (englishUrl: string) => string;
 * }>}
 */
export const LOCALE_UI_STRINGS = {
  en: {
    expandAll: 'Expand all',
    collapseAll: 'Collapse all',
    legalNotice:
      'ytup is an independent open-source project and is not affiliated with Google LLC or YouTube. YouTube is a trademark of Google LLC.',
    outdatedTitle: 'Translation may be outdated',
    outdatedBody: (englishUrl) =>
      `The English source document has been updated since this translation was last reviewed. See the [latest English version](${englishUrl}) for up-to-date details.`,
  },
  ko: {
    expandAll: '모두 펼치기',
    collapseAll: '모두 접기',
    legalNotice:
      'ytup은 독립 오픈소스 프로젝트이며 Google LLC 또는 YouTube와 제휴 관계가 아닙니다. YouTube는 Google LLC의 상표입니다.',
    outdatedTitle: '번역이 최신 원문과 다를 수 있습니다',
    outdatedBody: (englishUrl) =>
      `이 번역본이 마지막으로 검토된 이후 영어 원문이 업데이트되었습니다. 최신 내용은 [영어 원문 페이지](${englishUrl})를 참고하십시오.`,
  },
  ja: {
    expandAll: 'すべて展開',
    collapseAll: 'すべて折りたたむ',
    legalNotice:
      'ytup は独立したオープンソースプロジェクトであり、Google LLC または YouTube とは提携していません。YouTube は Google LLC の商標です。',
    outdatedTitle: '翻訳が最新ではない可能性があります',
    outdatedBody: (englishUrl) =>
      `この翻訳の最終レビュー以降に英語の原文が更新されています。最新の内容は[英語版の原文ページ](${englishUrl})をご確認ください。`,
  },
  zh: {
    expandAll: '全部展开',
    collapseAll: '全部折叠',
    legalNotice:
      'ytup 是一个独立的开源项目，与 Google LLC 或 YouTube 无隶属关系。YouTube 是 Google LLC 的商标。',
    outdatedTitle: '此翻译可能不是最新版本',
    outdatedBody: (englishUrl) =>
      `自上次审核此翻译以来，英文原文已更新。请查看[最新英文原文页面](${englishUrl})以获取准确信息。`,
  },
  es: {
    expandAll: 'Expandir todo',
    collapseAll: 'Contraer todo',
    legalNotice:
      'ytup es un proyecto independiente de código abierto y no está afiliado a Google LLC ni a YouTube. YouTube es una marca registrada de Google LLC.',
    outdatedTitle: 'Es posible que esta traducción esté desactualizada',
    outdatedBody: (englishUrl) =>
      `El documento original en inglés se ha actualizado desde la última revisión de esta traducción. Consulta la [versión más reciente en inglés](${englishUrl}) para ver los detalles actualizados.`,
  },
  pt: {
    expandAll: 'Expandir tudo',
    collapseAll: 'Recolher tudo',
    legalNotice:
      'ytup é um projeto independente de código aberto e não é afiliado à Google LLC nem ao YouTube. YouTube é uma marca registrada da Google LLC.',
    outdatedTitle: 'Esta tradução pode estar desatualizada',
    outdatedBody: (englishUrl) =>
      `O documento original em inglês foi atualizado desde a última revisão desta tradução. Consulte a [versão mais recente em inglês](${englishUrl}) para obter os detalhes atualizados.`,
  },
};

/**
 * Returns the primary language subtag (e.g. `'ko'` from `'ko-KR'` or `'ko-kr'`).
 *
 * @param {string | undefined} lang
 * @returns {string}
 */
export function getPrimaryLang(lang) {
  return (lang ?? 'en').trim().toLowerCase().split('-')[0];
}

/**
 * Returns localized UI chrome strings for a BCP-47 language tag (falling back to English).
 *
 * @param {string | undefined} lang
 */
export function getUiStringsForLang(lang) {
  return LOCALE_UI_STRINGS[getPrimaryLang(lang)] ?? LOCALE_UI_STRINGS.en;
}

/**
 * Returns the exact list of Google Fonts stylesheet URLs required for a page's BCP-47 language tag.
 *
 * @param {string | undefined} lang
 * @returns {string[]}
 */
export function getFontStylesheetsForLang(lang) {
  const localeSheet = LOCALE_FONT_STYLESHEETS[getPrimaryLang(lang)];
  return localeSheet ? [BASE_FONT_STYLESHEET, localeSheet] : [BASE_FONT_STYLESHEET];
}

/**
 * Returns Starlight's `locales` config object.
 * Returns `undefined` when only 'root' is enabled so Starlight omits the language switcher cleanly
 * while still serving English at root; returns full locale map once additional locales are enabled.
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
