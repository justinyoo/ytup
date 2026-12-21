import assert from 'node:assert/strict';
import test from 'node:test';
import {
  BASE_FONT_STYLESHEET,
  LOCALE_FONT_STYLESHEETS,
  getFontStylesheetsForLang,
} from '../src/config/locales.js';
import {
  rewriteBodyLinksAndCallouts,
  rewriteLinkTarget,
  transformPortableDoc,
} from '../src/lib/markdownTransform.js';

test('transformPortableDoc extracts H1 title, strips duplicate H1, and derives plain-text description', () => {
  const raw = [
    '# Quickstart for `ytup`',
    '',
    'Preview an upload with [`--dry-run`](../reference/commands.md#dry-run) and **zero** writes.',
    '',
    '## Step 1',
    '',
    'Run `ytup upload --dry-run`.',
  ].join('\n');

  const result = transformPortableDoc(raw, 'docs/getting-started/quickstart.md');
  assert.equal(result.title, 'Quickstart for ytup');
  assert.equal(result.description, 'Preview an upload with --dry-run and zero writes.');
  assert.ok(!result.body.startsWith('# '), 'H1 should be stripped from body');
  assert.match(result.body, /\[`--dry-run`\]\(\/ytup\/reference\/commands\/#dry-run\)/);
});

test('transformPortableDoc prefers explicit frontmatter over inferred title and description', () => {
  const raw = [
    '---',
    'title: Custom Title',
    'description: "Explicit summary"',
    '---',
    '# Ignored Heading',
    '',
    'Fallback paragraph.',
  ].join('\n');

  const result = transformPortableDoc(raw, 'docs/getting-started/quickstart.md');
  assert.equal(result.title, 'Custom Title');
  assert.equal(result.description, 'Explicit summary');
  assert.ok(!result.body.includes('# Ignored Heading'));
});

test('rewriteLinkTarget maps docs-internal links with base path and preserves locale prefix', () => {
  assert.equal(
    rewriteLinkTarget('installation.md', 'docs/getting-started/quickstart.md'),
    '/ytup/getting-started/installation/',
  );
  assert.equal(
    rewriteLinkTarget('../guides/uploading.md#resuming', 'docs/getting-started/quickstart.md'),
    '/ytup/guides/uploading/#resuming',
  );
  assert.equal(
    rewriteLinkTarget('../README.md', 'docs/getting-started/quickstart.md'),
    '/ytup/',
  );

  // Future #24 Korean locale routes
  assert.equal(
    rewriteLinkTarget('installation.md#using-npx', 'docs/ko/getting-started/quickstart.md'),
    '/ytup/ko/getting-started/installation/#using-npx',
  );
  assert.equal(
    rewriteLinkTarget('../guides/uploading.md', 'docs/ko/getting-started/quickstart.md'),
    '/ytup/ko/guides/uploading/',
  );
  assert.equal(
    rewriteLinkTarget('../README.md', 'docs/ko/getting-started/quickstart.md'),
    '/ytup/ko/',
  );
});

test('rewriteLinkTarget maps repository links outside docs/ to GitHub blob and tree URLs', () => {
  assert.equal(
    rewriteLinkTarget('../../CONTRIBUTING.md#build-test-and-pack', 'docs/getting-started/installation.md'),
    'https://github.com/justinyoo/ytup/blob/main/CONTRIBUTING.md#build-test-and-pack',
  );
  assert.equal(
    rewriteLinkTarget('../../samples/video.json', 'docs/reference/metadata-schema.md'),
    'https://github.com/justinyoo/ytup/blob/main/samples/video.json',
  );
  assert.equal(
    rewriteLinkTarget('../../samples/', 'docs/guides/uploading.md'),
    'https://github.com/justinyoo/ytup/tree/main/samples/',
  );
  assert.equal(
    rewriteLinkTarget('https://example.com/foo', 'docs/guides/uploading.md'),
    'https://example.com/foo',
  );
  assert.equal(
    rewriteLinkTarget('#local-anchor', 'docs/guides/uploading.md'),
    '#local-anchor',
  );
});

test('rewriteBodyLinksAndCallouts converts portable Note/Tip/Warning blockquotes and ignores code blocks', () => {
  const body = [
    '> **Note:** Check [Installation](installation.md) first.',
    '> Second line of the note.',
    '',
    '> **Warning:** Avoid sharing secrets.',
    '',
    '> Ordinary blockquote stays untouched.',
    '',
    'Inline `[link](installation.md)` stays verbatim.',
    '',
    '```markdown',
    '> **Note:** Inside fence stays verbatim [ref](installation.md).',
    '```',
  ].join('\n');

  const out = rewriteBodyLinksAndCallouts(body, 'docs/getting-started/quickstart.md');
  assert.match(out, /:::note\nCheck \[Installation\]\(\/ytup\/getting-started\/installation\/\) first\.\nSecond line of the note\.\n:::/);
  assert.match(out, /:::caution\nAvoid sharing secrets\.\n:::/);
  assert.match(out, /> Ordinary blockquote stays untouched\./);
  assert.match(out, /Inline `\[link\]\(installation\.md\)` stays verbatim\./);
  assert.match(out, /> \*\*Note:\*\* Inside fence stays verbatim \[ref\]\(installation\.md\)\./);
});

test('getFontStylesheetsForLang loads Korean webfonts only for ko locales', () => {
  const enSheets = getFontStylesheetsForLang('en');
  assert.deepEqual(enSheets, [BASE_FONT_STYLESHEET]);
  assert.ok(!enSheets.some((url) => url.includes('IBM+Plex+Sans+KR')));
  assert.ok(!enSheets.some((url) => url.includes('42dot+Sans')));
  assert.ok(!enSheets.some((url) => url.includes('Nanum+Gothic+Coding')));

  const enUsSheets = getFontStylesheetsForLang('en-US');
  assert.deepEqual(enUsSheets, [BASE_FONT_STYLESHEET]);

  const koSheets = getFontStylesheetsForLang('ko');
  assert.deepEqual(koSheets, [BASE_FONT_STYLESHEET, LOCALE_FONT_STYLESHEETS.ko]);
  assert.ok(koSheets[1].includes('42dot+Sans'));
  assert.ok(koSheets[1].includes('IBM+Plex+Sans+KR'));
  assert.ok(koSheets[1].includes('Nanum+Gothic+Coding'));

  const koKrSheets = getFontStylesheetsForLang('ko-KR');
  assert.deepEqual(koKrSheets, [BASE_FONT_STYLESHEET, LOCALE_FONT_STYLESHEETS.ko]);
});
