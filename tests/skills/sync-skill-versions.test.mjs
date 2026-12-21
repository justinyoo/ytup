import assert from "node:assert/strict";
import { mkdtemp, mkdir, readFile, rm, writeFile } from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import test from "node:test";
import { normalizeVersion, syncSkillVersions } from "../../.github/scripts/sync-skill-versions.mjs";

async function createFixture(t) {
  const root = await mkdtemp(path.join(os.tmpdir(), "ytup-sync-versions-"));
  t.after(() => rm(root, { recursive: true, force: true }));

  await mkdir(path.join(root, ".claude-plugin"), { recursive: true });
  await mkdir(path.join(root, ".codex-plugin"), { recursive: true });
  await mkdir(path.join(root, "skills", "demo-skill"), { recursive: true });

  await writeFile(path.join(root, "plugin.json"), JSON.stringify({ name: "ytup", version: "1.0.0" }, null, 2) + "\n");
  await writeFile(
    path.join(root, "marketplace.json"),
    JSON.stringify({
      name: "ytup",
      plugins: [
        { name: "ytup", source: "./", version: "1.0.0" },
        { name: "demo-skill", source: "./skills/demo-skill", version: "1.0.0" },
      ],
    }, null, 2) + "\n",
  );
  await writeFile(path.join(root, ".claude-plugin", "plugin.json"), JSON.stringify({ name: "ytup", version: "1.0.0" }, null, 2) + "\n");
  await writeFile(
    path.join(root, ".claude-plugin", "marketplace.json"),
    JSON.stringify({ name: "ytup", plugins: [{ name: "ytup", source: "./", version: "1.0.0" }] }, null, 2) + "\n",
  );
  await writeFile(path.join(root, ".codex-plugin", "plugin.json"), JSON.stringify({ name: "ytup", version: "1.0.0" }, null, 2) + "\n");
  await writeFile(path.join(root, "gemini-extension.json"), JSON.stringify({ name: "ytup", version: "1.0.0" }, null, 2) + "\n");
  await writeFile(
    path.join(root, "skills", "demo-skill", "plugin.json"),
    JSON.stringify({ name: "demo-skill", version: "1.0.0", skills: "./" }, null, 2) + "\n",
  );
  await writeFile(
    path.join(root, "skills", "demo-skill", "SKILL.md"),
    `---\nname: demo-skill\ndescription: Demo.\nmetadata:\n  version: "1.0.0"\n---\n\n# Demo\n\nExample body mentioning:\n  version: "9.9.9"\n`,
  );

  return root;
}

test("normalizeVersion accepts v-prefixed and bare SemVer and rejects invalid input", () => {
  assert.equal(normalizeVersion("0.6.0"), "0.6.0");
  assert.equal(normalizeVersion("v0.7.0"), "0.7.0");
  assert.equal(normalizeVersion("v1.2.3-rc.1"), "1.2.3-rc.1");
  for (const invalid of ["", "1.2", "v1.2", "latest", "0.6.0;rm -rf /"]) {
    assert.throws(() => normalizeVersion(invalid), /Invalid semantic version/);
  }
});

test("syncSkillVersions updates all manifests and frontmatter idempotently without touching body text", async (t) => {
  const root = await createFixture(t);

  // --check detects drift without mutating files.
  const dryCheck = await syncSkillVersions(root, "v0.7.0", { check: true });
  assert.equal(dryCheck.version, "0.7.0");
  assert.equal(dryCheck.updated.length, 8);
  assert.equal(JSON.parse(await readFile(path.join(root, "plugin.json"), "utf8")).version, "1.0.0");

  // Apply updates all 8 files.
  const first = await syncSkillVersions(root, "v0.7.0");
  assert.equal(first.updated.length, 8);

  for (const rel of [
    "plugin.json",
    ".claude-plugin/plugin.json",
    ".codex-plugin/plugin.json",
    "gemini-extension.json",
    "skills/demo-skill/plugin.json",
  ]) {
    const parsed = JSON.parse(await readFile(path.join(root, rel), "utf8"));
    assert.equal(parsed.version, "0.7.0", rel);
  }
  const marketplace = JSON.parse(await readFile(path.join(root, "marketplace.json"), "utf8"));
  assert.deepEqual(marketplace.plugins.map((entry) => entry.version), ["0.7.0", "0.7.0"]);
  const claudeMarketplace = JSON.parse(await readFile(path.join(root, ".claude-plugin", "marketplace.json"), "utf8"));
  assert.deepEqual(claudeMarketplace.plugins.map((entry) => entry.version), ["0.7.0"]);

  const skillMd = await readFile(path.join(root, "skills", "demo-skill", "SKILL.md"), "utf8");
  assert.match(skillMd, /^---\n[\s\S]*\n  version: "0\.7\.0"\n---/);
  assert.match(skillMd, /  version: "9\.9\.9"/, "body text must remain untouched");

  // Re-running is idempotent and check passes with zero drift.
  const second = await syncSkillVersions(root, "0.7.0");
  assert.deepEqual(second.updated, []);
  const verified = await syncSkillVersions(root, "0.7.0", { check: true });
  assert.deepEqual(verified.updated, []);
});
