// @ts-check

const GA4_ID_PATTERN = /^G-[A-Z0-9]{4,20}$/i;
const CLARITY_ID_PATTERN = /^[a-z0-9]{6,32}$/i;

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
 * Builds the inline GA4 `gtag` initialization script for a validated Measurement ID.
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
    'function gtag(){dataLayer.push(arguments);}',
    "gtag('js', new Date());",
    `gtag('config', ${JSON.stringify(safeId)});`,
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
  return `(function(c,l,a,r,i,t,y){c[a]=c[a]||function(){(c[a].q=c[a].q||[]).push(arguments)};t=l.createElement(r);t.async=1;t.src="https://www.clarity.ms/tag/"+i;y=l.getElementsByTagName(r)[0];y.parentNode.insertBefore(t,y);})(window,document,"clarity","script",${JSON.stringify(safeId)});`;
}
