// @ts-check

const GA4_ID_PATTERN = /^G-[A-Z0-9]{4,20}$/i;
const CLARITY_ID_PATTERN = /^[a-z0-9]{6,32}$/i;

export const CONSENT_STORAGE_KEY = 'ytup-analytics-consent';

export const CONSENT_STATES = Object.freeze({
  GRANTED: 'granted',
  DENIED: 'denied',
});

/**
 * Validates and normalizes a Google Analytics 4 Measurement ID (e.g. `G-FNSTGZP0TN`).
 * Returns `null` for empty or malformed values so untrusted text is never interpolated into HTML.
 *
 * @param {unknown} value
 * @returns {string | null}
 */
export function sanitizeGaMeasurementId(value) {
  if (typeof value !== 'string') return null;
  const trimmed = value.trim();
  if (!GA4_ID_PATTERN.test(trimmed)) return null;
  return trimmed.toUpperCase();
}

/**
 * Validates a Microsoft Clarity Project ID (alphanumeric identifier, typically 10 characters).
 * Returns `null` for empty or malformed values so untrusted text is never interpolated into HTML.
 *
 * @param {unknown} value
 * @returns {string | null}
 */
export function sanitizeClarityProjectId(value) {
  if (typeof value !== 'string') return null;
  const trimmed = value.trim();
  if (!CLARITY_ID_PATTERN.test(trimmed)) return null;
  return trimmed;
}

/**
 * Resolves validated analytics IDs from build-time environment variables.
 *
 * @param {Record<string, unknown> | undefined} env
 * @returns {{ gaMeasurementId: string | null; clarityProjectId: string | null }}
 */
export function resolveAnalyticsConfig(env) {
  return {
    gaMeasurementId: sanitizeGaMeasurementId(env?.PUBLIC_GA_MEASUREMENT_ID),
    clarityProjectId: sanitizeClarityProjectId(env?.PUBLIC_CLARITY_PROJECT_ID),
  };
}

/**
 * Returns whether at least one analytics provider is configured in the current build.
 *
 * @param {{ gaMeasurementId?: string | null; clarityProjectId?: string | null } | null | undefined} config
 * @returns {boolean}
 */
export function hasActiveAnalytics(config) {
  return Boolean(config?.gaMeasurementId || config?.clarityProjectId);
}

/**
 * Serializes a string as an inline JS literal safe for embedding inside HTML `<script>` blocks.
 *
 * @param {string} value
 * @returns {string}
 */
function serializeInlineJsString(value) {
  return JSON.stringify(value)
    .replace(/</g, '\\u003c')
    .replace(/>/g, '\\u003e')
    .replace(/\u2028/g, '\\u2028')
    .replace(/\u2029/g, '\\u2029');
}

/**
 * Builds the inline GA4 `gtag` initialization script with Google Consent Mode v2
 * default-denied signals declared before `gtag('config', ...)`.
 *
 * @param {string} measurementId
 * @returns {string}
 */
export function buildGaBootstrapScript(measurementId) {
  const safeId = sanitizeGaMeasurementId(measurementId);
  if (!safeId) {
    throw new Error(`Invalid GA4 Measurement ID: ${measurementId}`);
  }
  return [
    'window.dataLayer = window.dataLayer || [];',
    'function gtag(){window.dataLayer.push(arguments);}',
    'window.gtag = gtag;',
    "gtag('consent', 'default', { analytics_storage: 'denied', ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied' });",
    "gtag('js', new Date());",
    `gtag('config', ${serializeInlineJsString(safeId)});`,
  ].join('\n');
}

/**
 * Builds the official async Microsoft Clarity bootstrap script for a validated Project ID.
 *
 * @param {string} projectId
 * @returns {string}
 */
export function buildClarityBootstrapScript(projectId) {
  const safeId = sanitizeClarityProjectId(projectId);
  if (!safeId) {
    throw new Error(`Invalid Microsoft Clarity Project ID: ${projectId}`);
  }
  return `(function(c,l,a,r,i,t,y){c[a]=c[a]||function(){(c[a].q=c[a].q||[]).push(arguments)};t=l.createElement(r);t.async=1;t.src="https://www.clarity.ms/tag/"+i;y=l.getElementsByTagName(r)[0];y.parentNode.insertBefore(t,y);})(window,document,"clarity","script",${serializeInlineJsString(safeId)});`;
}

/**
 * Builds the unified inline `<head>` consent & analytics bootstrap script.
 *
 * - Declares Google Consent Mode v2 defaults (`denied` for analytics and all ad signals)
 *   before `gtag('config', ...)` and before `gtag/js` loads.
 * - Restores a persisted `'granted'` choice immediately for returning visitors while keeping
 *   ad signals permanently `'denied'`.
 * - Defers Microsoft Clarity script injection until explicit `'granted'` consent (zero requests
 *   or cookies before opt-in) and signals Clarity Consent API v2 (`consentv2`) on grant/revoke.
 * - Exposes `window.__ytupConsent = { storageKey, get, set }` for the consent banner and footer.
 *
 * @param {{ gaMeasurementId?: string | null; clarityProjectId?: string | null }} config
 * @returns {string}
 */
export function buildConsentBootstrapScript({ gaMeasurementId = null, clarityProjectId = null } = {}) {
  const safeGaId = gaMeasurementId ? sanitizeGaMeasurementId(gaMeasurementId) : null;
  const safeClarityId = clarityProjectId ? sanitizeClarityProjectId(clarityProjectId) : null;

  if (gaMeasurementId && !safeGaId) {
    throw new Error(`Invalid GA4 Measurement ID: ${gaMeasurementId}`);
  }
  if (clarityProjectId && !safeClarityId) {
    throw new Error(`Invalid Microsoft Clarity Project ID: ${clarityProjectId}`);
  }
  if (!safeGaId && !safeClarityId) {
    throw new Error('At least one valid analytics ID is required.');
  }

  const lines = [
    '(function(){',
    `var KEY = ${serializeInlineJsString(CONSENT_STORAGE_KEY)};`,
    "var GRANTED = 'granted';",
    "var DENIED = 'denied';",
    'var memoryState = null;',
    'function readConsent(){',
    '  try {',
    '    var stored = window.localStorage.getItem(KEY);',
    '    if (stored === GRANTED || stored === DENIED) { memoryState = stored; return stored; }',
    '  } catch (_) {}',
    '  return memoryState;',
    '}',
    'function writeConsent(value){',
    '  memoryState = value;',
    '  try { window.localStorage.setItem(KEY, value); } catch (_) {}',
    '}',
    'var initial = readConsent();',
  ];

  if (safeGaId) {
    lines.push(
      'window.dataLayer = window.dataLayer || [];',
      'function gtag(){window.dataLayer.push(arguments);}',
      'window.gtag = gtag;',
      "gtag('consent', 'default', { analytics_storage: 'denied', ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied' });",
      "if (initial === GRANTED) { gtag('consent', 'update', { analytics_storage: 'granted', ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied' }); }",
      "gtag('js', new Date());",
      `gtag('config', ${serializeInlineJsString(safeGaId)});`,
    );
  }

  if (safeClarityId) {
    lines.push(
      'var clarityLoaded = false;',
      'function enableClarity(){',
      '  if (!clarityLoaded) {',
      '    clarityLoaded = true;',
      `    ${buildClarityBootstrapScript(safeClarityId)}`,
      '  }',
      "  window.clarity('consentv2', { ad_Storage: 'denied', analytics_Storage: 'granted' });",
      '}',
      'if (initial === GRANTED) { enableClarity(); }',
    );
  }

  lines.push(
    'function setConsent(choice){',
    '  if (choice !== GRANTED && choice !== DENIED) return readConsent();',
    '  writeConsent(choice);',
  );

  if (safeGaId) {
    lines.push(
      "  window.gtag('consent', 'update', { analytics_storage: choice, ad_storage: 'denied', ad_user_data: 'denied', ad_personalization: 'denied' });",
    );
  }

  if (safeClarityId) {
    lines.push(
      '  if (choice === GRANTED) {',
      '    enableClarity();',
      "  } else if (typeof window.clarity === 'function') {",
      "    window.clarity('consentv2', { ad_Storage: 'denied', analytics_Storage: 'denied' });",
      '  }',
    );
  }

  lines.push(
    "  try { window.dispatchEvent(new CustomEvent('ytup:consent-change', { detail: { state: choice } })); } catch (_) {}",
    '  return choice;',
    '}',
    'window.__ytupConsent = { storageKey: KEY, get: readConsent, set: setConsent };',
    '})();',
  );

  return lines.join('\n');
}
