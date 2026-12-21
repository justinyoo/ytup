import assert from 'node:assert/strict';
import test from 'node:test';
import {
  buildClarityBootstrapScript,
  buildGaBootstrapScript,
  resolveAnalyticsConfig,
  sanitizeClarityProjectId,
  sanitizeGaMeasurementId,
} from '../src/lib/analytics.js';

test('sanitizeGaMeasurementId accepts valid GA4 IDs and rejects empty or malformed values', () => {
  assert.equal(sanitizeGaMeasurementId('G-FNSTGZP0TN'), 'G-FNSTGZP0TN');
  assert.equal(sanitizeGaMeasurementId('  g-fnstgzp0tn  '), 'G-FNSTGZP0TN');
  assert.equal(sanitizeGaMeasurementId(''), null);
  assert.equal(sanitizeGaMeasurementId(undefined), null);
  assert.equal(sanitizeGaMeasurementId('UA-12345-1'), null);
  assert.equal(sanitizeGaMeasurementId('G-1234");alert(1)//'), null);
});

test('sanitizeClarityProjectId accepts valid alphanumeric IDs and rejects malformed values', () => {
  assert.equal(sanitizeClarityProjectId('abc123defg'), 'abc123defg');
  assert.equal(sanitizeClarityProjectId('  AbC123dEfG  '), 'AbC123dEfG');
  assert.equal(sanitizeClarityProjectId(''), null);
  assert.equal(sanitizeClarityProjectId(undefined), null);
  assert.equal(sanitizeClarityProjectId('short'), null);
  assert.equal(sanitizeClarityProjectId('abc123"</script>'), null);
});

test('resolveAnalyticsConfig reads PUBLIC_GA_MEASUREMENT_ID and PUBLIC_CLARITY_PROJECT_ID', () => {
  assert.deepEqual(resolveAnalyticsConfig({}), {
    gaMeasurementId: null,
    clarityProjectId: null,
  });
  assert.deepEqual(
    resolveAnalyticsConfig({
      PUBLIC_GA_MEASUREMENT_ID: 'G-FNSTGZP0TN',
      PUBLIC_CLARITY_PROJECT_ID: 'k9x8m7n6p5',
    }),
    {
      gaMeasurementId: 'G-FNSTGZP0TN',
      clarityProjectId: 'k9x8m7n6p5',
    },
  );
});

test('bootstrap script builders emit valid GA4 and Clarity snippets and reject invalid IDs', () => {
  const ga = buildGaBootstrapScript('G-FNSTGZP0TN');
  assert.match(ga, /window\.dataLayer = window\.dataLayer \|\| \[\];/);
  assert.match(ga, /gtag\('config', "G-FNSTGZP0TN"\);/);
  assert.throws(() => buildGaBootstrapScript('invalid'));

  const clarity = buildClarityBootstrapScript('k9x8m7n6p5');
  assert.match(clarity, /https:\/\/www\.clarity\.ms\/tag\//);
  assert.match(clarity, /"k9x8m7n6p5"/);
  assert.throws(() => buildClarityBootstrapScript('bad!id'));
});
