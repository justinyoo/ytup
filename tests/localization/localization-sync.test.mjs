import assert from "node:assert/strict";
import { mkdir, mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";
import {
  checkLocalizationSync,
  formatMarkdownSummary,
  mapSourceToLocalizedPath,
  sha256Normalized,
  writeLocaleStates,
} from "../../.github/scripts/check-localization-sync.mjs";

const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");

async function createFixtureRepo() {
  const root = await mkdtemp(path.join(os.tmpdir(), "ytup-loc-sync-"));
  await mkdir(path.join(root, ".github", "skills", "localizations", "rules"), { recursive: true });
  await mkdir(path.join(root, "docs", "getting-started"), { recursive: true });
  await mkdir(path.join(root, "skills", "ytup-setup"), { recursive: true });
  await mkdir(path.join(root, "website", "src", "content", "docs"), { recursive: true });
  await mkdir(path.join(root, "website", "src", "data", "home"), { recursive: true });

  await writeFile(path.join(root, ".github/skills/localizations/rules/ko-kr.md"), "# ko-kr\n");
  await writeFile(path.join(root, "README.md"), "# ytup\n\nEnglish README.\n");
  await writeFile(path.join(root, "docs/README.md"), "# Docs\n");
  await writeFile(path.join(root, "docs/getting-started/quickstart.md"), "# Quickstart\n\nStep 1.\n");
  await writeFile(path.join(root, "skills/README.md"), "# Skills\n");
  await writeFile(path.join(root, "skills/ytup-setup/SKILL.md"), "---\nname: ytup-setup\n---\n");
  await writeFile(path.join(root, "skills/ytup-setup/README.md"), "# ytup Setup\n");
  await writeFile(path.join(root, "website/src/content/docs/index.mdx"), "---\ntitle: ytup\n---\n");
  await writeFile(path.join(root, "website/src/content/docs/privacy.mdx"), "---\ntitle: Privacy Notice\n---\n");
  await writeFile(path.join(root, "website/src/data/home/root.js"), "export const homeCopy = {};\n");

  return root;
}

test("mapSourceToLocalizedPath maps all ytup canonical source categories", () => {
  assert.equal(mapSourceToLocalizedPath("README.md", "ko-kr"), "README.ko-kr.md");
  assert.equal(mapSourceToLocalizedPath("docs/README.md", "ja-jp"), "docs/ja-jp/README.md");
  assert.equal(
    mapSourceToLocalizedPath("docs/guides/uploading.md", "zh-cn"),
    "docs/zh-cn/guides/uploading.md",
  );
  assert.equal(mapSourceToLocalizedPath("skills/README.md", "es-es"), "skills/README.es-es.md");
  assert.equal(
    mapSourceToLocalizedPath("skills/ytup-setup/README.md", "pt-br"),
    "skills/ytup-setup/README.pt-br.md",
  );
  assert.equal(
    mapSourceToLocalizedPath("website/src/content/docs/index.mdx", "ko-kr"),
    "website/src/content/docs/ko-kr/index.mdx",
  );
  assert.equal(
    mapSourceToLocalizedPath("website/src/content/docs/privacy.mdx", "ko-kr"),
    "website/src/content/docs/ko-kr/privacy.mdx",
  );
  assert.equal(
    mapSourceToLocalizedPath("website/src/data/home/root.js", "ko-kr"),
    "website/src/data/home/ko-kr.js",
  );
});

test("sha256Normalized treats CRLF, CR, and LF identically", () => {
  const lf = sha256Normalized("line1\nline2\n");
  const crlf = sha256Normalized("line1\r\nline2\r\n");
  const cr = sha256Normalized("line1\rline2\r");
  assert.equal(crlf, lf);
  assert.equal(cr, lf);
});

test("checkLocalizationSync detects missing, in-sync, stale, human-edited, and orphaned states", async () => {
  const root = await createFixtureRepo();
  try {
    // 1. Initially all 8 canonical sources are missing for ko-kr
    const initial = await checkLocalizationSync(root);
    assert.equal(initial.hasIssues, true);
    assert.equal(initial.sourceCount, 8);
    assert.equal(initial.locales[0].missing.length, 8);

    // 2. Write localized counterparts for all 8 sources
    await mkdir(path.join(root, "docs", "ko-kr", "getting-started"), { recursive: true });
    await mkdir(path.join(root, "website", "src", "content", "docs", "ko-kr"), { recursive: true });
    await writeFile(path.join(root, "README.ko-kr.md"), "# ytup\n\n한국어 README.\n");
    await writeFile(path.join(root, "docs/ko-kr/README.md"), "# 문서\n");
    await writeFile(path.join(root, "docs/ko-kr/getting-started/quickstart.md"), "# 빠른 시작\n\n1단계.\n");
    await writeFile(path.join(root, "skills/README.ko-kr.md"), "# 스킬\n");
    await writeFile(path.join(root, "skills/ytup-setup/README.ko-kr.md"), "# ytup 설정\n");
    await writeFile(path.join(root, "website/src/content/docs/ko-kr/index.mdx"), "---\ntitle: ytup\n---\n");
    await writeFile(path.join(root, "website/src/content/docs/ko-kr/privacy.mdx"), "---\ntitle: 개인정보 처리방침\n---\n");
    await writeFile(path.join(root, "website/src/data/home/ko-kr.js"), "export const homeCopy = {};\n");

    // Without state file -> all 8 are unindexed (missingState)
    const unindexed = await checkLocalizationSync(root);
    assert.equal(unindexed.hasIssues, true);
    assert.equal(unindexed.locales[0].missingState.length, 8);

    // 3. Write state baselines -> all 8 in sync
    const written = await writeLocaleStates(root);
    assert.equal(written[0].recorded, 8);
    const synced = await checkLocalizationSync(root);
    assert.equal(synced.hasIssues, false);
    assert.equal(synced.locales[0].inSync.length, 8);

    // 4. Mutate English source (stale), mutate localized file (humanEdited), add orphan localized doc
    await writeFile(path.join(root, "docs/getting-started/quickstart.md"), "# Quickstart\n\nStep 1 & 2.\n");
    await writeFile(path.join(root, "README.ko-kr.md"), "# ytup\n\n사람이 직접 다듬은 README.\n");
    await writeFile(path.join(root, "docs/ko-kr/getting-started/removed.md"), "# 삭제된 문서\n");

    const drifted = await checkLocalizationSync(root);
    assert.equal(drifted.hasIssues, true);
    const ko = drifted.locales[0];
    assert.deepEqual(
      ko.stale.map((item) => item.source),
      ["docs/getting-started/quickstart.md"],
    );
    assert.deepEqual(
      ko.humanEdited.map((item) => item.source),
      ["README.md"],
    );
    assert.deepEqual(
      ko.orphaned.map((item) => item.localized),
      ["docs/ko-kr/getting-started/removed.md"],
    );

    const summary = formatMarkdownSummary(drifted);
    assert.match(summary, /`ko-kr` stale.*docs\/getting-started\/quickstart\.md/);
    assert.match(summary, /`ko-kr` human-edited.*README\.ko-kr\.md/);
    assert.match(summary, /`ko-kr` orphaned.*docs\/ko-kr\/getting-started\/removed\.md/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test("writeLocaleStates refuses to overwrite malformed state metadata", async () => {
  const root = await createFixtureRepo();
  try {
    await mkdir(path.join(root, ".github", "localization-state"), { recursive: true });
    await writeFile(
      path.join(root, ".github/localization-state/ko-kr.json"),
      "{ invalid json",
      "utf8",
    );
    const report = await checkLocalizationSync(root);
    assert.equal(report.hasIssues, true);
    assert.ok(report.locales[0].malformedState);
    await assert.rejects(() => writeLocaleStates(root), /Refusing to overwrite malformed state file/);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test("localization-sync workflow enforces repository security baseline", async () => {
  const source = await readFile(
    path.join(repoRoot, ".github", "workflows", "localization-sync.yml"),
    "utf8",
  );
  assert.doesNotMatch(source, /pull_request_target\s*:/);
  assert.match(source, /^permissions:\r?\n  contents: read\s*$/m);
  assert.match(source, /^      copilot-requests: write\s*$/m);
  assert.match(source, /GITHUB_TOKEN:\s*\$\{\{\s*github\.token\s*\}\}/);
  assert.doesNotMatch(source, /COPILOT_GITHUB_TOKEN/);
  assert.match(source, /persist-credentials:\s*false/);
  for (const match of source.matchAll(/uses:\s*[^@\s]+@([^\s#]+)/g)) {
    assert.match(match[1], /^[a-f0-9]{40}$/, `Action must be pinned to 40-char SHA: ${match[0]}`);
  }
  const lines = source.replace(/\r\n?/g, "\n").split("\n");
  for (let i = 0; i < lines.length; i += 1) {
    const match = lines[i].match(/^(\s*)(?:-\s+)?run:\s*(.*)$/);
    if (!match) continue;
    let script = match[2];
    if (/^[>|][-+]?$/.test(script)) {
      const indent = match[1].length;
      for (i += 1; i < lines.length; i += 1) {
        const lineIndent = lines[i].match(/^\s*/)[0].length;
        if (lines[i].trim() && lineIndent <= indent) {
          i -= 1;
          break;
        }
        script += `\n${lines[i]}`;
      }
    }
    assert.doesNotMatch(script, /\$\{\{/, "run blocks must read expressions via env: instead of inline interpolation");
  }
});
