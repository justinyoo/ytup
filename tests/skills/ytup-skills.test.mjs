import assert from "node:assert/strict";
import { access, readFile, readdir } from "node:fs/promises";
import path from "node:path";
import test from "node:test";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const SKILLS = ["ytup-setup", "ytup-prepare", "ytup-upload", "ytup-update"];

const read = (...parts) => readFile(path.join(root, ...parts), "utf8");
const stripCodeBlocks = (markdown) => markdown.replace(/```[\s\S]*?```/g, "");

async function markdownFilesUnder(...parts) {
  const dir = path.join(root, ...parts);
  const found = [];
  for (const entry of await readdir(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      found.push(...await markdownFilesUnder(...parts, entry.name));
    } else if (entry.name.endsWith(".md")) {
      found.push(full);
    }
  }
  return found;
}

test("each ytup skill has valid portable frontmatter, trigger boundaries, and sibling handoffs", async () => {
  for (const name of SKILLS) {
    const [skillMd, pluginRaw] = await Promise.all([
      read("skills", name, "SKILL.md"),
      read("skills", name, "plugin.json"),
    ]);
    const plugin = JSON.parse(pluginRaw);
    const frontmatter = skillMd.match(/^---\n([\s\S]*?)\n---/);
    assert.ok(frontmatter, `${name}: missing YAML frontmatter`);
    const keys = [...frontmatter[1].matchAll(/^([a-z][a-z-]*):/gm)].map((match) => match[1]);
    assert.deepEqual(keys, ["name", "description", "metadata"], `${name}: unexpected frontmatter keys`);
    const unfolded = frontmatter[1].replace(/\s+/g, " ");
    assert.match(frontmatter[1], new RegExp(`^name: ${name}$`, "m"));
    assert.match(unfolded, /\*\*WORKFLOW SKILL\*\* - /);
    assert.match(unfolded, /\bUSE FOR:/);
    assert.match(unfolded, /\bDO NOT USE FOR:/);

    const version = frontmatter[1].match(/^  version: "([^"]+)"$/m);
    assert.ok(version, `${name}: missing quoted metadata.version`);
    assert.equal(version[1], plugin.version, `${name}: SKILL.md version must match plugin.json`);

    for (const sibling of SKILLS.filter((other) => other !== name)) {
      assert.match(
        frontmatter[1],
        new RegExp(`\\b${sibling}\\b`),
        `${name}: DO NOT USE FOR boundary should name sibling skill ${sibling}`,
      );
    }

    assert.match(skillMd, /^## Workflow$/m, `${name}: missing Workflow section`);
    assert.match(skillMd, /^## Safety$/m, `${name}: missing Safety section`);
    assert.match(skillMd, /^## Exit Criteria$/m, `${name}: missing Exit Criteria section`);
  }
});

test("skills and references enforce the scoped @ytup/cli runner and never suggest unscoped npx ytup", async () => {
  const files = [
    ...(await markdownFilesUnder("skills")),
    path.join(root, "docs", "skills-installation-guide.md"),
  ];
  for (const file of files) {
    const text = await readFile(file, "utf8");
    const rel = path.relative(root, file);
    assert.doesNotMatch(
      text,
      /\bnpx(?:\s+-y)?\s+ytup\b/,
      `${rel}: must use scoped @ytup/cli instead of unscoped 'npx ytup'`,
    );
  }

  for (const name of SKILLS) {
    const [skillMd, conventions] = await Promise.all([
      read("skills", name, "SKILL.md"),
      read("skills", name, "references", "cli-conventions.md"),
    ]);
    assert.match(skillMd, /npx -y @ytup\/cli/, `${name}/SKILL.md: missing @ytup/cli runner`);
    assert.match(skillMd, /dnx ytup --/, `${name}/SKILL.md: missing dnx ytup -- runner`);
    assert.match(conventions, /npx -y @ytup\/cli/, `${name}/references/cli-conventions.md: missing @ytup/cli runner`);
    assert.match(conventions, /dnx ytup --/, `${name}/references/cli-conventions.md: missing dnx ytup -- runner`);
    for (const code of ["`0`", "`1`", "`2`", "`3`", "`130`"]) {
      assert.ok(conventions.includes(code), `${name}/references/cli-conventions.md: missing exit code ${code}`);
    }
  }
});

test("skills preserve ~/.ytup credential isolation, --json, and dry-run approval invariants", async () => {
  for (const name of SKILLS) {
    const skillMd = await read("skills", name, "SKILL.md");
    assert.match(skillMd, /^---\n[\s\S]*?\n---\n\n> \[!CAUTION\]\n/, `${name}: must start body with a [!CAUTION] safety callout`);
    assert.match(skillMd, /~\/\.ytup/, `${name}: must explicitly forbid accessing ~/.ytup`);
    assert.match(skillMd, /--json/, `${name}: must use machine-readable --json output`);
    assert.match(skillMd, /--dry-run/, `${name}: must reference --dry-run`);
  }

  const setup = await read("skills", "ytup-setup", "SKILL.md");
  assert.match(setup, /auth init.*--dry-run --json/i);
  assert.match(setup, /defaults set.*--dry-run --json/i);
  assert.match(setup, /auth login/i);

  const prepare = await read("skills", "ytup-prepare", "SKILL.md");
  assert.match(prepare, /local-only/i);
  assert.match(prepare, /zero.*quota/i);
  assert.match(prepare, /validate.*--json/i);

  const upload = await read("skills", "ytup-upload", "SKILL.md");
  assert.match(upload, /auth status.*--json/i);
  assert.match(upload, /--dry-run --no-input --json/);
  assert.match(upload, /--no-input --yes --json/);

  const update = await read("skills", "ytup-update", "SKILL.md");
  const updateRef = await read("skills", "ytup-update", "references", "update-constraints-and-quota.md");
  assert.match(update, /--dry-run --no-input --json/);
  assert.match(update, /--no-input --yes --json/);
  assert.match(updateRef, /ytup defaults.*applies only to `ytup upload`/i);
  assert.match(updateRef, /20 MiB/);
  assert.match(updateRef, /ASR/);
});

test("each skill README documents GitHub Copilot CLI marketplace install and copyable prompt", async () => {
  for (const name of SKILLS) {
    const readme = await read("skills", name, "README.md");
    assert.match(readme, /copilot plugin marketplace add justinyoo\/ytup/);
    assert.match(readme, new RegExp(`copilot plugin install ${name}@ytup`));
    assert.match(readme, new RegExp(`^/${name} `, "m"));
    assert.match(readme, /\]\(SKILL\.md\)/);
    assert.match(readme, /\]\(\.\.\/\.\.\/docs\/skills-installation-guide\.md\)/);
  }
});

test("all relative Markdown links in skills/ and docs/skills-installation-guide.md resolve", async () => {
  const files = [
    ...(await markdownFilesUnder("skills")),
    path.join(root, "docs", "skills-installation-guide.md"),
  ];
  for (const file of files) {
    const content = stripCodeBlocks(await readFile(file, "utf8"));
    const links = [...content.matchAll(/!?\[[^\]]*\]\(([^)\s]+)(?:\s+"[^"]*")?\)/g)];
    for (const [, href] of links) {
      if (/^https?:\/\//.test(href) || href.startsWith("#") || href.startsWith("mailto:")) {
        continue;
      }
      const clean = href.split("#")[0].split("?")[0];
      if (!clean) continue;
      const target = path.resolve(path.dirname(file), clean);
      await assert.doesNotReject(
        access(target),
        `${path.relative(root, file)}: broken relative link '${href}'`,
      );
    }
  }
});

test("each skill ships a Vally capability eval specification targeting that skill", async () => {
  for (const name of SKILLS) {
    const evalPath = path.join("skills", name, "evals", name, "eval.yaml");
    const spec = await read(evalPath);
    assert.match(spec, new RegExp(`^name: ${name}$`, "m"), `${evalPath}: name mismatch`);
    assert.match(spec, /^type: capability$/m, `${evalPath}: expected capability eval`);
    assert.match(spec, new RegExp(`required:\\s*\\[${name}\\]`), `${evalPath}: missing skill-invocation grader`);
    assert.match(spec, /type: prompt/, `${evalPath}: missing prompt grader`);
    assert.match(spec, /- type: diff-empty/, `${evalPath}: preview stimuli should enforce diff-empty`);

    // Vally 0.23+ enforces every grader as must-pass by default; deprecated scoring blocks and advisory overrides are disallowed.
    assert.doesNotMatch(spec, /^scoring:\s*$/m, `${evalPath}: remove deprecated scoring block`);
    assert.doesNotMatch(spec, /must_pass:\s*false/, `${evalPath}: safety graders must remain must-pass`);
    const promptThresholds = [...spec.matchAll(/^\s+threshold:\s*([0-9.]+)$/gm)].map((match) => Number(match[1]));
    assert.ok(promptThresholds.length > 0, `${evalPath}: missing per-grader prompt threshold`);
    for (const value of promptThresholds) {
      assert.ok(value >= 0.75, `${evalPath}: prompt grader threshold ${value} must be at least 0.75`);
    }
  }
});
