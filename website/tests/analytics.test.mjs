import assert from 'node:assert/strict';
import test from 'node:test';
import vm from 'node:vm';
import {
  CONSENT_STATES,
  CONSENT_STORAGE_KEY,
  buildClarityBootstrapScript,
  buildConsentBootstrapScript,
  buildGaBootstrapScript,
  hasActiveAnalytics,
  resolveAnalyticsConfig,
  sanitizeClarityProjectId,
  sanitizeGaMeasurementId,
} from '../src/lib/analytics.js';

function runConsentScriptInSandbox(script, { initialStorage = {}, throwOnStorage = false } = {}) {
  const storageMap = new Map(Object.entries(initialStorage));
  const insertedScripts = [];
  const dispatchedEvents = [];

  const anchorScript = {
    parentNode: {
      insertBefore(node) {
        insertedScripts.push(node);
        return node;
      },
    },
  };

  const localStorage = {
    getItem(key) {
      if (throwOnStorage) throw new Error('Storage blocked');
      return storageMap.has(key) ? storageMap.get(key) : null;
    },
    setItem(key, value) {
      if (throwOnStorage) throw new Error('Storage blocked');
      storageMap.set(key, String(value));
    },
  };

  const document = {
    createElement(tag) {
      return { tagName: tag.toUpperCase(), async: 0, src: '' };
    },
    getElementsByTagName() {
      return [anchorScript];
    },
  };

  class FakeCustomEvent {
    constructor(type, init) {
      this.type = type;
      this.detail = init?.detail;
    }
  }

  const windowObj = {
    localStorage,
    dispatchEvent(event) {
      dispatchedEvents.push(event);
      return true;
    },
  };

  const sandbox = {
    window: windowObj,
    document,
    CustomEvent: FakeCustomEvent,
    Date,
  };
  vm.runInNewContext(script, sandbox);

  const normalizeArgs = (args) =>
    Array.from(args, (item) =>
      item && typeof item === 'object' && !(item instanceof Date)
        ? Object.assign({}, item)
        : item,
    );

  const getDataLayerCalls = () => Array.from(windowObj.dataLayer ?? [], normalizeArgs);
  const getClarityCalls = () => Array.from(windowObj.clarity?.q ?? [], normalizeArgs);
  const dataLayerCalls = getDataLayerCalls();

  return {
    window: windowObj,
    storageMap,
    insertedScripts,
    dispatchedEvents,
    getDataLayerCalls,
    initialDataLayerCalls: dataLayerCalls,
    getClarityCalls,
  };
}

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
  const empty = resolveAnalyticsConfig({});
  assert.deepEqual(empty, {
    gaMeasurementId: null,
    clarityProjectId: null,
  });
  assert.equal(hasActiveAnalytics(empty), false);

  const both = resolveAnalyticsConfig({
    PUBLIC_GA_MEASUREMENT_ID: 'G-FNSTGZP0TN',
    PUBLIC_CLARITY_PROJECT_ID: 'k9x8m7n6p5',
  });
  assert.deepEqual(both, {
    gaMeasurementId: 'G-FNSTGZP0TN',
    clarityProjectId: 'k9x8m7n6p5',
  });
  assert.equal(hasActiveAnalytics(both), true);
  assert.equal(hasActiveAnalytics({ gaMeasurementId: 'G-FNSTGZP0TN', clarityProjectId: null }), true);
  assert.equal(hasActiveAnalytics({ gaMeasurementId: null, clarityProjectId: 'k9x8m7n6p5' }), true);
});

test('buildGaBootstrapScript declares Consent Mode v2 default-denied before gtag config', () => {
  const ga = buildGaBootstrapScript('G-FNSTGZP0TN');
  const consentDefaultIdx = ga.indexOf("gtag('consent', 'default'");
  const jsIdx = ga.indexOf("gtag('js'");
  const configIdx = ga.indexOf('gtag(\'config\', "G-FNSTGZP0TN")');

  assert.ok(consentDefaultIdx > 0, 'Expected Consent Mode v2 default call');
  assert.ok(jsIdx > consentDefaultIdx, 'gtag("js") must follow consent default');
  assert.ok(configIdx > jsIdx, 'gtag("config") must follow gtag("js")');
  assert.match(ga, /analytics_storage:\s*'denied'/);
  assert.match(ga, /ad_storage:\s*'denied'/);
  assert.match(ga, /ad_user_data:\s*'denied'/);
  assert.match(ga, /ad_personalization:\s*'denied'/);
  assert.throws(() => buildGaBootstrapScript('invalid'));

  const clarity = buildClarityBootstrapScript('k9x8m7n6p5');
  assert.match(clarity, /https:\/\/www\.clarity\.ms\/tag\//);
  assert.match(clarity, /"k9x8m7n6p5"/);
  assert.throws(() => buildClarityBootstrapScript('bad!id'));
});

test('buildConsentBootstrapScript defaults to denied, defers Clarity until opt-in, and handles grant/revoke', () => {
  const script = buildConsentBootstrapScript({
    gaMeasurementId: 'G-FNSTGZP0TN',
    clarityProjectId: 'k9x8m7n6p5',
  });
  const env = runConsentScriptInSandbox(script);

  assert.equal(env.window.__ytupConsent.storageKey, CONSENT_STORAGE_KEY);
  assert.equal(env.window.__ytupConsent.get(), null);

  // Initial GA4 calls: Consent Mode v2 default-denied -> js -> config
  assert.equal(env.initialDataLayerCalls.length, 3);
  assert.deepEqual(env.initialDataLayerCalls[0], [
    'consent',
    'default',
    {
      analytics_storage: 'denied',
      ad_storage: 'denied',
      ad_user_data: 'denied',
      ad_personalization: 'denied',
    },
  ]);
  assert.equal(env.initialDataLayerCalls[1][0], 'js');
  assert.deepEqual(env.initialDataLayerCalls[2], ['config', 'G-FNSTGZP0TN']);

  // Clarity must NOT be injected or pinged before explicit opt-in
  assert.equal(env.insertedScripts.length, 0);
  assert.equal(env.window.clarity, undefined);

  // Accept consent -> updates GA4 analytics_storage only, loads Clarity once, sends consentv2
  assert.equal(env.window.__ytupConsent.set(CONSENT_STATES.GRANTED), 'granted');
  assert.equal(env.storageMap.get(CONSENT_STORAGE_KEY), 'granted');
  assert.equal(env.window.__ytupConsent.get(), 'granted');

  const afterAcceptGa = env.getDataLayerCalls();
  assert.deepEqual(afterAcceptGa[3], [
    'consent',
    'update',
    {
      analytics_storage: 'granted',
      ad_storage: 'denied',
      ad_user_data: 'denied',
      ad_personalization: 'denied',
    },
  ]);
  assert.equal(env.insertedScripts.length, 1);
  assert.equal(env.insertedScripts[0].src, 'https://www.clarity.ms/tag/k9x8m7n6p5');
  assert.deepEqual(env.getClarityCalls(), [
    ['consentv2', { ad_Storage: 'denied', analytics_Storage: 'granted' }],
  ]);
  assert.equal(env.dispatchedEvents.at(-1)?.type, 'ytup:consent-change');
  assert.equal(env.dispatchedEvents.at(-1)?.detail?.state, 'granted');

  // Re-accepting must not inject a duplicate Clarity script tag
  env.window.__ytupConsent.set('granted');
  assert.equal(env.insertedScripts.length, 1);

  // Revoking consent -> sets denied, updates GA4 and emits Clarity consentv2 denied to clear cookies
  assert.equal(env.window.__ytupConsent.set(CONSENT_STATES.DENIED), 'denied');
  assert.equal(env.storageMap.get(CONSENT_STORAGE_KEY), 'denied');
  assert.deepEqual(env.getDataLayerCalls().at(-1), [
    'consent',
    'update',
    {
      analytics_storage: 'denied',
      ad_storage: 'denied',
      ad_user_data: 'denied',
      ad_personalization: 'denied',
    },
  ]);
  assert.deepEqual(env.getClarityCalls().at(-1), [
    'consentv2',
    { ad_Storage: 'denied', analytics_Storage: 'denied' },
  ]);

  // Unknown choices are ignored
  assert.equal(env.window.__ytupConsent.set('invalid'), 'denied');
});

test('buildConsentBootstrapScript restores persisted granted preference before gtag config and loads Clarity', () => {
  const script = buildConsentBootstrapScript({
    gaMeasurementId: 'G-FNSTGZP0TN',
    clarityProjectId: 'k9x8m7n6p5',
  });
  const env = runConsentScriptInSandbox(script, {
    initialStorage: { [CONSENT_STORAGE_KEY]: 'granted' },
  });

  assert.equal(env.window.__ytupConsent.get(), 'granted');
  assert.equal(env.initialDataLayerCalls.length, 4);
  assert.deepEqual(env.initialDataLayerCalls[0], [
    'consent',
    'default',
    {
      analytics_storage: 'denied',
      ad_storage: 'denied',
      ad_user_data: 'denied',
      ad_personalization: 'denied',
    },
  ]);
  assert.deepEqual(env.initialDataLayerCalls[1], [
    'consent',
    'update',
    {
      analytics_storage: 'granted',
      ad_storage: 'denied',
      ad_user_data: 'denied',
      ad_personalization: 'denied',
    },
  ]);
  assert.equal(env.initialDataLayerCalls[2][0], 'js');
  assert.deepEqual(env.initialDataLayerCalls[3], ['config', 'G-FNSTGZP0TN']);
  assert.equal(env.insertedScripts.length, 1);
  assert.deepEqual(env.getClarityCalls(), [
    ['consentv2', { ad_Storage: 'denied', analytics_Storage: 'granted' }],
  ]);
});

test('buildConsentBootstrapScript keeps Clarity unloaded when denied and degrades gracefully if localStorage throws', () => {
  const script = buildConsentBootstrapScript({
    gaMeasurementId: 'G-FNSTGZP0TN',
    clarityProjectId: 'k9x8m7n6p5',
  });

  const deniedEnv = runConsentScriptInSandbox(script, {
    initialStorage: { [CONSENT_STORAGE_KEY]: 'denied' },
  });
  assert.equal(deniedEnv.window.__ytupConsent.get(), 'denied');
  assert.equal(deniedEnv.insertedScripts.length, 0);
  assert.equal(deniedEnv.window.clarity, undefined);
  deniedEnv.window.__ytupConsent.set('denied');
  assert.equal(deniedEnv.insertedScripts.length, 0);

  const blockedStorageEnv = runConsentScriptInSandbox(script, { throwOnStorage: true });
  assert.equal(blockedStorageEnv.window.__ytupConsent.get(), null);
  assert.equal(blockedStorageEnv.window.__ytupConsent.set('granted'), 'granted');
  assert.equal(blockedStorageEnv.window.__ytupConsent.get(), 'granted');
  assert.equal(blockedStorageEnv.insertedScripts.length, 1);
});

test('buildConsentBootstrapScript supports single-provider builds and rejects empty or invalid IDs', () => {
  const gaOnly = buildConsentBootstrapScript({ gaMeasurementId: 'G-FNSTGZP0TN' });
  assert.doesNotMatch(gaOnly, /clarity\.ms/);
  const gaEnv = runConsentScriptInSandbox(gaOnly);
  assert.equal(gaEnv.window.__ytupConsent.set('granted'), 'granted');
  assert.equal(gaEnv.insertedScripts.length, 0);

  const clarityOnly = buildConsentBootstrapScript({ clarityProjectId: 'k9x8m7n6p5' });
  assert.doesNotMatch(clarityOnly, /dataLayer/);
  const clarityEnv = runConsentScriptInSandbox(clarityOnly);
  assert.equal(clarityEnv.insertedScripts.length, 0);
  assert.equal(clarityEnv.window.__ytupConsent.set('granted'), 'granted');
  assert.equal(clarityEnv.insertedScripts.length, 1);

  assert.throws(() => buildConsentBootstrapScript({}));
  assert.throws(() => buildConsentBootstrapScript({ gaMeasurementId: 'UA-123' }));
  assert.throws(() => buildConsentBootstrapScript({ clarityProjectId: 'bad!' }));
});
