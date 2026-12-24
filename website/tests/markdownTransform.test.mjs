import assert from 'node:assert/strict';
import { mkdir, mkdtemp, rm, writeFile } from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import test from 'node:test';
import {
  BASE_FONT_STYLESHEET,
  LOCALE_FONT_STYLESHEETS,
  getFontStylesheetsForLang,
  getLocalePrefixForLang,
  getUiStringsForLang,
} from '../src/config/locales.js';
import {
  checkLocalizedDocOutdated,
  computeNormalizedSha256,
} from '../src/lib/localizationState.js';
import {
  bashToPowerShell,
  buildOutdatedBannerMarkdown,
  extractMermaidDiagrams,
  extractTabGroups,
  renderMermaidBlockHtml,
  renderStarlightTabsHtml,
  rewriteBodyLinksAndCallouts,
  rewriteLinkTarget,
  stripInlineMarkdown,
  transformPortableDoc,
  wrapTablesHtml,
} from '../src/lib/markdownTransform.js';

test('stripInlineMarkdown removes nested and unclosed HTML tags completely', () => {
  assert.equal(stripInlineMarkdown('Hello <<script>script>world</script> <img'), 'Hello world img');
  assert.equal(stripInlineMarkdown('Safe <a href="x">**link**</a> and <script'), 'Safe link and script');
});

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

  // Multi-locale routes (ko-kr, ja-jp, zh-cn, es-es, pt-br)
  assert.equal(
    rewriteLinkTarget('installation.md#설치-없이-실행하기', 'docs/ko-kr/getting-started/quickstart.md'),
    '/ytup/ko-kr/getting-started/installation/#설치-없이-실행하기',
  );
  assert.equal(
    rewriteLinkTarget('../guides/uploading.md', 'docs/ja-jp/getting-started/quickstart.md'),
    '/ytup/ja-jp/guides/uploading/',
  );
  assert.equal(
    rewriteLinkTarget('../README.md', 'docs/ko-kr/getting-started/quickstart.md'),
    '/ytup/ko-kr/',
  );
  assert.equal(
    rewriteLinkTarget('../../../CONTRIBUTING.md', 'docs/zh-cn/getting-started/installation.md'),
    'https://github.com/justinyoo/ytup/blob/main/CONTRIBUTING.md',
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

test('rewriteBodyLinksAndCallouts converts localized callouts and GitHub alert syntax across locales', () => {
  const ko = rewriteBodyLinksAndCallouts(
    '> **참고:** [설치](installation.md)를 확인합니다.\n\n> **주의:** 비밀 파일을 삭제하지 마십시오.',
    'docs/ko-kr/getting-started/quickstart.md',
  );
  assert.match(ko, /:::note\n\[설치\]\(\/ytup\/ko-kr\/getting-started\/installation\/\)를 확인합니다\.\n:::/);
  assert.match(ko, /:::caution\n비밀 파일을 삭제하지 마십시오\.\n:::/);

  const ja = rewriteBodyLinksAndCallouts(
    '> **注：** テストモードで確認します。\n\n> **注意：** 削除すると戻せません。',
    'docs/ja-jp/getting-started/google-cloud-setup.md',
  );
  assert.match(ja, /:::note\nテストモードで確認します。\n:::/);
  assert.match(ja, /:::caution\n削除すると戻せません。\n:::/);

  const zh = rewriteBodyLinksAndCallouts(
    '> **说明：** 先运行预览。\n\n> [!CAUTION]\n> 删除后不可恢复。',
    'docs/zh-cn/getting-started/google-cloud-setup.md',
  );
  assert.match(zh, /:::note\n先运行预览。\n:::/);
  assert.match(zh, /:::caution\n删除后不可恢复。\n:::/);

  const esPt = rewriteBodyLinksAndCallouts(
    '> **Precaución:** Revisa los permisos.\n\n> **Observação:** Use `--dry-run`.',
    'docs/es-es/getting-started/quickstart.md',
  );
  assert.match(esPt, /:::caution\nRevisa los permisos\.\n:::/);
  assert.match(esPt, /:::note\nUse `--dry-run`\.\n:::/);
});

test('getFontStylesheetsForLang loads CJK webfonts strictly per locale and keeps Latin locales lightweight', () => {
  for (const latinTag of ['en', 'en-US', 'es', 'es-ES', 'pt', 'pt-BR']) {
    const sheets = getFontStylesheetsForLang(latinTag);
    assert.deepEqual(sheets, [BASE_FONT_STYLESHEET], `${latinTag} should only load base Latin fonts`);
  }

  const koSheets = getFontStylesheetsForLang('ko-KR');
  assert.deepEqual(koSheets, [BASE_FONT_STYLESHEET, LOCALE_FONT_STYLESHEETS.ko]);
  assert.ok(koSheets[1].includes('42dot+Sans'));
  assert.ok(koSheets[1].includes('IBM+Plex+Sans+KR'));
  assert.ok(koSheets[1].includes('Nanum+Gothic+Coding'));

  const jaSheets = getFontStylesheetsForLang('ja-JP');
  assert.deepEqual(jaSheets, [BASE_FONT_STYLESHEET, LOCALE_FONT_STYLESHEETS.ja]);
  assert.ok(jaSheets[1].includes('LINE+Seed+JP'));
  assert.ok(jaSheets[1].includes('IBM+Plex+Sans+JP'));
  assert.ok(jaSheets[1].includes('M+PLUS+1+Code'));

  const zhSheets = getFontStylesheetsForLang('zh-CN');
  assert.deepEqual(zhSheets, [BASE_FONT_STYLESHEET, LOCALE_FONT_STYLESHEETS.zh]);
  assert.ok(zhSheets[1].includes('Noto+Sans+SC'));
});

test('checkLocalizedDocOutdated detects hash drift and buildOutdatedBannerMarkdown formats localized caution aside', async () => {
  const tempRoot = await mkdtemp(path.join(os.tmpdir(), 'ytup-loc-state-'));
  try {
    await mkdir(path.join(tempRoot, 'docs', 'getting-started'), { recursive: true });
    await mkdir(path.join(tempRoot, '.github', 'localization-state'), { recursive: true });

    const originalEn = '# Quickstart\r\n\r\nHello world.\r\n';
    await writeFile(path.join(tempRoot, 'docs', 'getting-started', 'quickstart.md'), originalEn, 'utf8');

    const recordedHash = computeNormalizedSha256('# Quickstart\n\nHello world.\n');
    await writeFile(
      path.join(tempRoot, '.github', 'localization-state', 'ko-kr.json'),
      JSON.stringify({
        version: 1,
        files: {
          'docs/getting-started/quickstart.md': {
            source_commit: null,
            source_sha256: recordedHash,
            localized_sha256: 'abc',
          },
        },
      }),
      'utf8',
    );

    const fresh = await checkLocalizedDocOutdated({
      repoRoot: tempRoot,
      locale: 'ko-kr',
      sourceRepoRelPath: 'docs/getting-started/quickstart.md',
    });
    assert.equal(fresh.outdated, false);

    // Mutate English source -> must flag outdated
    await writeFile(
      path.join(tempRoot, 'docs', 'getting-started', 'quickstart.md'),
      '# Quickstart\n\nUpdated content.\n',
      'utf8',
    );
    const stale = await checkLocalizedDocOutdated({
      repoRoot: tempRoot,
      locale: 'ko-kr',
      sourceRepoRelPath: 'docs/getting-started/quickstart.md',
    });
    assert.equal(stale.outdated, true);

    const banner = buildOutdatedBannerMarkdown('ko-KR', '/ytup/getting-started/quickstart/');
    assert.match(banner, /^:::caution\[/);
    assert.ok(banner.includes(getUiStringsForLang('ko-KR').outdatedTitle));
    assert.ok(banner.includes('(/ytup/getting-started/quickstart/)'));
    assert.match(banner, /\n:::$/);
  } finally {
    await rm(tempRoot, { recursive: true, force: true });
  }
});

test('bashToPowerShell converts trailing backslash continuations to backticks while preserving comments', () => {
  const input = [
    '# Comment with trailing \\',
    'ytup update \\',
    '  --video-id abc \\',
    '  --dry-run',
  ].join('\n');

  assert.equal(
    bashToPowerShell(input),
    [
      '# Comment with trailing \\',
      'ytup update `',
      '  --video-id abc `',
      '  --dry-run',
    ].join('\n'),
  );
});

test('extractTabGroups handles explicit comment tabs, explicit shell pairs, and auto PowerShell tabs', () => {
  const md = [
    '<!-- tabs:install -->',
    '<!-- tab:npm -->',
    '```bash',
    'npm install --global @ytup/cli',
    '```',
    '<!-- tab:.NET -->',
    '```bash',
    'dotnet tool install --global ytup',
    '```',
    '<!-- /tabs -->',
    '',
    '```bash',
    'ytup auth status',
    '```',
    '',
    '```bash',
    'ytup update \\',
    '  --video-id abc \\',
    '  --dry-run',
    '```',
    '',
    '```bash',
    './ytup auth status',
    '```',
    '',
    '```powershell',
    './ytup.exe auth status',
    '```',
  ].join('\n');

  const { markdown, groups } = extractTabGroups(md);
  assert.equal(groups.length, 3);

  // Group 0: explicit install tabs
  assert.equal(groups[0].syncKey, 'install');
  assert.deepEqual(
    groups[0].tabs.map((t) => t.label),
    ['npm', '.NET'],
  );

  // Unpaired single-line bash stays inline in markdown
  assert.match(markdown, /```bash\nytup auth status\n```/);

  // Group 1: multiline bash auto-paired with PowerShell backticks
  assert.equal(groups[1].syncKey, 'shell');
  assert.deepEqual(
    groups[1].tabs.map((t) => t.label),
    ['Bash / zsh', 'PowerShell'],
  );
  assert.match(groups[1].tabs[1].markdown, /```powershell\nytup update `\n  --video-id abc `\n  --dry-run\n```/);

  // Group 2: explicit bash + powershell pair
  assert.equal(groups[2].syncKey, 'shell');
  assert.match(groups[2].tabs[1].markdown, /\.\/ytup\.exe auth status/);

  const html = renderStarlightTabsHtml(groups[0], ['<p>npm</p>', '<p>dotnet</p>'], 0, 'quickstart');
  assert.match(html, /<ytup-tabs data-sync-key="install">/);
  assert.match(html, /aria-selected="true" tabindex="0">npm<\/a>/);
  assert.match(html, /aria-selected="false" tabindex="-1">\.NET<\/a>/);
  assert.match(html, /<ytup-tabs-restore><\/ytup-tabs-restore>/);
});

test('extractTabGroups preserves list indentation for nested multiline shell blocks', () => {
  const md = [
    '- Sample command:',
    '',
    '  ```bash',
    '  ffmpeg \\',
    '    -t 10 video.mp4',
    '  ```',
  ].join('\n');

  const { markdown, groups } = extractTabGroups(md);
  assert.equal(groups.length, 1);
  assert.match(markdown, /^  <div data-ytup-tab-group="0"><\/div>$/m);
  assert.equal(groups[0].tabs[0].markdown, '```bash\nffmpeg \\\n  -t 10 video.mp4\n```');
  assert.equal(groups[0].tabs[1].markdown, '```powershell\nffmpeg `\n  -t 10 video.mp4\n```');
});

test('extractMermaidDiagrams extracts mermaid fences into renderable containers and keeps other blocks intact', () => {
  const md = [
    'Intro text.',
    '',
    '```mermaid',
    'flowchart LR',
    '    A[Validate] --> B[Upload]',
    '```',
    '',
    '```json',
    '{ "ok": true }',
    '```',
  ].join('\n');

  const { markdown, diagrams } = extractMermaidDiagrams(md);
  assert.equal(diagrams.length, 1);
  assert.match(markdown, /<div data-ytup-mermaid="0"><\/div>/);
  assert.match(markdown, /```json\n\{ "ok": true \}\n```/);

  const html = renderMermaidBlockHtml(diagrams[0].code, 0, 'architecture/overview');
  assert.match(html, /class="ytup-mermaid-frame not-content"/);
  assert.match(html, /data-mermaid-id="ytup-mermaid-architecture-overview-0"/);
  assert.match(html, /A\[Validate\] --&gt; B\[Upload\]/);
});

test('wrapTablesHtml wraps rendered HTML tables in a scroll container', () => {
  const input = '<p>Intro</p><table><thead><tr><th>A</th></tr></thead><tbody><tr><td>1</td></tr></tbody></table><p>End</p>';
  assert.equal(
    wrapTablesHtml(input),
    '<p>Intro</p><div class="ytup-table-scroll"><table><thead><tr><th>A</th></tr></thead><tbody><tr><td>1</td></tr></tbody></table></div><p>End</p>',
  );
});

test('getLocalePrefixForLang and getUiStringsForLang provide privacy and consent copy across all 6 locales', () => {
  const expectedPrefixes = [
    ['en', ''],
    ['ko-KR', '/ko-kr'],
    ['ja-JP', '/ja-jp'],
    ['zh-CN', '/zh-cn'],
    ['es-ES', '/es-es'],
    ['pt-BR', '/pt-br'],
  ];

  for (const [lang, expectedPrefix] of expectedPrefixes) {
    assert.equal(getLocalePrefixForLang(lang), expectedPrefix);
    const ui = getUiStringsForLang(lang);
    for (const key of [
      'privacyNotice',
      'cookieSettings',
      'consentTitle',
      'consentDescription',
      'consentAccept',
      'consentDecline',
      'consentClose',
      'consentStatusAccepted',
      'consentStatusDeclined',
    ]) {
      assert.equal(typeof ui[key], 'string', `Missing UI string '${key}' for '${lang}'`);
      assert.ok(ui[key].trim().length > 0, `Empty UI string '${key}' for '${lang}'`);
    }
  }
});
