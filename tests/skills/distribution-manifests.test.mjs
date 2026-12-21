// Portions adapted from justinyoo/skills and jongio/skills, copyright (c) 2026 Justin Yoo & Jon Gallant.
// SPDX-License-Identifier: MIT. See the repository LICENSE for license terms.
import assert from "node:assert/strict";
import { existsSync } from "node:fs";
import { readFile, readdir } from "node:fs/promises";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const read = (...parts) => readFile(path.join(root, ...parts), "utf8");
const parse = async (...parts) => JSON.parse(await read(...parts));
const escapeRegex = (value) => value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");

const BASE_KEYWORDS = new Set(["youtube", "ytup", "skills", "agent-skills"]);
const PNG_SIGNATURE = Buffer.from("89504e470d0a1a0a", "hex");
const ALLOWED_PNG_CHUNKS = new Set(["IHDR", "sBIT", "PLTE", "pHYs", "caBX", "IDAT", "IEND"]);

async function skillNames() {
  const skillsDir = path.join(root, "skills");
  if (!existsSync(skillsDir)) return [];
  return (await readdir(skillsDir, { withFileTypes: true }))
    .filter(
      (entry) =>
        entry.isDirectory() &&
        existsSync(path.join(skillsDir, entry.name, "SKILL.md")),
    )
    .map((entry) => entry.name)
    .sort();
}

function assertRunBlocksUseEnvironment(source) {
  const lines = source.replace(/\r\n?/g, "\n").split("\n");
  for (let index = 0; index < lines.length; index += 1) {
    const match = lines[index].match(/^(\s*)(?:-\s+)?run:\s*(.*)$/);
    if (!match) continue;
    let script = match[2];
    if (/^[>|][-+]?$/.test(script)) {
      const indentation = match[1].length;
      for (index += 1; index < lines.length; index += 1) {
        const lineIndentation = lines[index].match(/^\s*/)[0].length;
        if (lines[index].trim() && lineIndentation <= indentation) {
          index -= 1;
          break;
        }
        script += `\n${lines[index]}`;
      }
    }
    assert.doesNotMatch(script, /\$\{\{/);
  }
}

function assertRunnerJobsHaveTimeouts(source) {
  const lines = source.replace(/\r\n?/g, "\n").split("\n");
  for (let index = 0; index < lines.length; index += 1) {
    if (!/^    runs-on:\s*\S+/.test(lines[index])) continue;
    let start = index;
    while (start > 0 && !/^  [A-Za-z0-9_-]+:\s*$/.test(lines[start])) start -= 1;
    let end = index + 1;
    while (
      end < lines.length &&
      !/^  [A-Za-z0-9_-]+:\s*$/.test(lines[end]) &&
      !(/^\S/.test(lines[end]) && lines[end].trim())
    ) {
      end += 1;
    }
    assert.match(lines.slice(start, end).join("\n"), /^    timeout-minutes:\s*\d+/m);
  }
}

function assertStrictThumbnailPng(bytes, label) {
  assert.ok(bytes.length >= 33, `${label}: too small`);
  assert.ok(bytes.subarray(0, 8).equals(PNG_SIGNATURE), `${label}: invalid PNG signature`);
  let offset = 8;
  let sawIhdr = false;
  let sawIdat = false;
  let sawIend = false;
  while (offset < bytes.length) {
    assert.ok(bytes.length - offset >= 12, `${label}: truncated chunk`);
    const length = bytes.readUInt32BE(offset);
    const type = bytes.subarray(offset + 4, offset + 8).toString("latin1");
    assert.ok(ALLOWED_PNG_CHUNKS.has(type), `${label}: disallowed PNG chunk ${type}`);
    assert.equal(sawIend, false, `${label}: trailing bytes after IEND`);
    const data = bytes.subarray(offset + 8, offset + 8 + length);
    if (type === "IHDR") {
      assert.equal(sawIhdr, false, `${label}: duplicate IHDR`);
      assert.equal(length, 13, `${label}: invalid IHDR length`);
      assert.equal(data.readUInt32BE(0), 1024, `${label}: width must be 1024`);
      assert.equal(data.readUInt32BE(4), 1024, `${label}: height must be 1024`);
      assert.equal(data[12], 0, `${label}: interlace must be 0`);
      sawIhdr = true;
    } else if (type === "IDAT") {
      sawIdat = true;
    } else if (type === "IEND") {
      assert.equal(length, 0, `${label}: IEND must be empty`);
      sawIend = true;
    }
    offset += 12 + length;
  }
  assert.ok(sawIhdr && sawIdat && sawIend, `${label}: missing required PNG chunks`);
}

test("all cross-agent manifests share one identity and version", async () => {
  const [
    rootPlugin,
    rootMarketplace,
    agentsMarketplace,
    codexPlugin,
    claudePlugin,
    claudeMarketplace,
    cursorMarketplace,
    geminiExtension,
  ] = await Promise.all([
    parse("plugin.json"),
    parse("marketplace.json"),
    parse(".agents", "plugins", "marketplace.json"),
    parse(".codex-plugin", "plugin.json"),
    parse(".claude-plugin", "plugin.json"),
    parse(".claude-plugin", "marketplace.json"),
    parse(".cursor-plugin", "marketplace.json"),
    parse("gemini-extension.json"),
  ]);
  for (const manifest of [
    rootPlugin,
    rootMarketplace,
    agentsMarketplace,
    codexPlugin,
    claudePlugin,
    claudeMarketplace,
    cursorMarketplace,
    geminiExtension,
  ]) {
    assert.equal(manifest.name, "ytup");
  }
  assert.equal(
    rootPlugin.repository,
    `${rootPlugin.author.url}/ytup`,
  );

  const expectedVersion = rootPlugin.version;
  assert.equal(codexPlugin.version, expectedVersion);
  assert.equal(claudePlugin.version, expectedVersion);
  assert.equal(geminiExtension.version, expectedVersion);
  for (const entry of rootMarketplace.plugins) {
    assert.equal(entry.version, expectedVersion, `marketplace.json entry ${entry.name}`);
  }
  for (const entry of claudeMarketplace.plugins) {
    assert.equal(entry.version, expectedVersion, `.claude-plugin/marketplace.json entry ${entry.name}`);
  }
});

test("Copilot marketplace registers every canonical skill and matches frontmatter", async () => {
  const names = await skillNames();
  const marketplace = await parse("marketplace.json");
  const aggregate = marketplace.name;
  const registered = marketplace.plugins
    .filter((entry) => entry.name !== aggregate)
    .map((entry) => entry.name)
    .sort();
  assert.deepEqual(registered, names);

  const plugin = await parse("plugin.json");
  assert.deepEqual(
    plugin.keywords.filter((keyword) => !BASE_KEYWORDS.has(keyword)).sort(),
    names,
  );

  for (const entry of marketplace.plugins) {
    assert.match(entry.source, /^\.\/(?:skills\/[a-z0-9-]+)?$/);
    const resolved = path.resolve(root, entry.source);
    assert.equal(path.relative(root, resolved).startsWith(".."), false);
    const entryManifest = JSON.parse(await readFile(path.join(resolved, "plugin.json"), "utf8"));
    assert.equal(entryManifest.name, entry.name);
    assert.equal(entryManifest.version, entry.version);
    if (entry.name !== aggregate) {
      assert.equal(entryManifest.skills, "./");
      const skillMdPath = path.join(resolved, entryManifest.skills, "SKILL.md");
      assert.ok(existsSync(skillMdPath), `missing SKILL.md for ${entry.name}`);
      assert.ok(existsSync(path.join(resolved, "README.md")), `missing README.md for ${entry.name}`);
      const skillText = await readFile(skillMdPath, "utf8");
      assert.match(skillText, new RegExp(`^name:\\s*${escapeRegex(entry.name)}\\s*$`, "m"));
      assert.match(skillText, new RegExp(`^  version:\\s*"${escapeRegex(entry.version)}"\\s*$`, "m"));
    }
  }
});

test("skill thumbnails pass strict 1024x1024 PNG checks when present", async () => {
  for (const name of await skillNames()) {
    const thumbPath = path.join(root, "skills", name, "thumbnail.png");
    if (!existsSync(thumbPath)) continue;
    assertStrictThumbnailPng(await readFile(thumbPath), `skills/${name}/thumbnail.png`);
  }
});

test("Dependabot covers packaged npm directories and omits .github/tools/vally", async () => {
  const dependabot = await read(".github", "dependabot.yml");
  // GitHub Dependabot rejects npm PRs touching files under .github/ (dependabot/dependabot-core#15721).
  assert.doesNotMatch(dependabot, /^\s*directory:\s*["']?\/\.github\/tools\/vally\/?["']?\s*(?:#.*)?$/m);
  const expectedDirectories = [];
  if (existsSync(path.join(root, "website", "package.json"))) {
    expectedDirectories.push("/website");
  }
  for (const name of await skillNames()) {
    if (existsSync(path.join(root, "skills", name, "package.json"))) {
      expectedDirectories.push(`/skills/${name}`);
      assert.match(
        dependabot,
        new RegExp(`^\\s*directory:\\s*["']?/skills/${escapeRegex(name)}/?["']?\\s*(?:#.*)?$`, "m"),
      );
    } else {
      assert.doesNotMatch(
        dependabot,
        new RegExp(`^\\s*directory:\\s*["']?/skills/${escapeRegex(name)}/?["']?\\s*(?:#.*)?$`, "m"),
      );
    }
  }
  const npmDirectories = [...dependabot.matchAll(/package-ecosystem: npm\r?\n\s+directory: ([^\r\n]+)/g)]
    .map((match) => match[1].trim())
    .sort();
  assert.deepEqual(npmDirectories, expectedDirectories.sort());
});

test("skill-lint workflow enforces the security baseline", async () => {
  const source = await read(".github", "workflows", "skill-lint.yml");
  assert.doesNotMatch(source, /pull_request_target\s*:/);
  assert.match(source, /^permissions:\s*$/m);
  assertRunnerJobsHaveTimeouts(source);
  for (const match of source.matchAll(/uses:\s*[^@\s]+@([^\s#]+)/g)) {
    assert.match(match[1], /^[a-f0-9]{40}$/);
  }
  assert.match(source, /persist-credentials:\s*false/);
  assertRunBlocksUseEnvironment(source);
  for (const line of source.split(/\r?\n/)) {
    if (/\bnpm (?:ci|install)\b/.test(line)) {
      assert.match(line, /--ignore-scripts/);
    }
  }
  assert.match(source, /SKILLS_VALIDATION_DIR="\$RUNNER_TEMP\/skills-validation"/);
  assert.match(source, /echo "SKILLS_VALIDATION_DIR=\$SKILLS_VALIDATION_DIR" >> "\$GITHUB_ENV"/);
  assert.match(source, /npm ci --prefix "\$SKILLS_VALIDATION_DIR" --ignore-scripts/);
  assert.doesNotMatch(source, /scripts\/skills-repo|copilot-requests:\s*write/);
  for (const rel of [".skills-repo", "skills-repo.config.json", "skills/create-skill"]) {
    assert.equal(existsSync(path.join(root, rel)), false, rel);
  }
});
