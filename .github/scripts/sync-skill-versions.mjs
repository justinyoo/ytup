/** Synchronize plugin, marketplace, and SKILL.md versions across the repository. */
import { execFileSync } from "node:child_process";
import { existsSync } from "node:fs";
import { readFile, readdir, writeFile } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

const SEMVER_PATTERN =
  /^\d+\.\d+\.\d+(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$/;

const ROOT_SINGLE_VERSION_MANIFESTS = [
  ["plugin.json"],
  [".claude-plugin", "plugin.json"],
  [".codex-plugin", "plugin.json"],
  ["gemini-extension.json"],
];

const ROOT_MARKETPLACE_MANIFESTS = [
  ["marketplace.json"],
  [".claude-plugin", "marketplace.json"],
];

export function normalizeVersion(input) {
  if (typeof input !== "string") {
    throw new Error("Version must be a non-empty string.");
  }
  const trimmed = input.trim().replace(/^v/, "");
  if (!SEMVER_PATTERN.test(trimmed)) {
    throw new Error(`Invalid semantic version: '${input}'. Expected format such as 0.6.0 or v0.6.0.`);
  }
  return trimmed;
}

export function resolveLatestGitTagVersion(root, { includePrerelease = false } = {}) {
  const raw = execFileSync("git", ["tag", "-l", "v[0-9]*.[0-9]*.[0-9]*", "--sort=-v:refname"], {
    cwd: root,
    encoding: "utf8",
  });
  const tags = raw
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter(Boolean)
    .filter((tag) => includePrerelease || !tag.includes("-"));
  if (tags.length === 0) {
    throw new Error("No matching v* Git tag found in this repository.");
  }
  return normalizeVersion(tags[0]);
}

function updateSkillFrontmatterVersion(markdown, version, label) {
  const newline = markdown.includes("\r\n") ? "\r\n" : "\n";
  const match = markdown.match(/^(---\r?\n)([\s\S]*?)(\r?\n---)/);
  if (!match) {
    throw new Error(`${label}: missing YAML frontmatter.`);
  }
  const versionLine = /^([ \t]+version:[ \t]*)"[^"]*"([ \t]*)$/m;
  if (!versionLine.test(match[2])) {
    throw new Error(`${label}: missing quoted metadata.version in YAML frontmatter.`);
  }
  const updatedFrontmatter = match[2].replace(versionLine, `$1"${version}"$2`);
  return `${match[1]}${updatedFrontmatter}${match[3]}${markdown.slice(match[0].length)}`.replace(
    /\r?\n/g,
    newline,
  );
}

async function discoverSkillDirectories(root) {
  const skillsDir = path.join(root, "skills");
  if (!existsSync(skillsDir)) return [];
  const entries = await readdir(skillsDir, { withFileTypes: true });
  return entries
    .filter((entry) => entry.isDirectory() && existsSync(path.join(skillsDir, entry.name, "SKILL.md")))
    .map((entry) => entry.name)
    .sort();
}

export async function syncSkillVersions(root, rawVersion, { check = false } = {}) {
  const version = normalizeVersion(rawVersion);
  const absRoot = path.resolve(root);
  const updated = [];

  async function syncFile(relParts, transform) {
    const filePath = path.join(absRoot, ...relParts);
    if (!existsSync(filePath)) return;
    const relPath = relParts.join("/");
    const current = await readFile(filePath, "utf8");
    const next = transform(current, relPath);
    if (next !== current) {
      updated.push(relPath);
      if (!check) {
        await writeFile(filePath, next, "utf8");
      }
    }
  }

  for (const relParts of ROOT_SINGLE_VERSION_MANIFESTS) {
    await syncFile(relParts, (text) => {
      const data = JSON.parse(text);
      data.version = version;
      return `${JSON.stringify(data, null, 2)}\n`;
    });
  }

  for (const relParts of ROOT_MARKETPLACE_MANIFESTS) {
    await syncFile(relParts, (text, label) => {
      const data = JSON.parse(text);
      if (!Array.isArray(data.plugins)) {
        throw new Error(`${label}: expected 'plugins' array.`);
      }
      for (const entry of data.plugins) {
        if (Object.hasOwn(entry, "version")) {
          entry.version = version;
        }
      }
      return `${JSON.stringify(data, null, 2)}\n`;
    });
  }

  for (const name of await discoverSkillDirectories(absRoot)) {
    await syncFile(["skills", name, "plugin.json"], (text) => {
      const data = JSON.parse(text);
      data.version = version;
      return `${JSON.stringify(data, null, 2)}\n`;
    });

    await syncFile(["skills", name, "SKILL.md"], (text, label) =>
      updateSkillFrontmatterVersion(text, version, label),
    );
  }

  return { version, updated };
}

function parseCliArgs(argv) {
  const options = { version: null, fromTag: false, includePrerelease: false, check: false, root: process.cwd() };
  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === "--from-tag") options.fromTag = true;
    else if (arg === "--include-prerelease") options.includePrerelease = true;
    else if (arg === "--check") options.check = true;
    else if (arg === "--root") {
      if (!argv[i + 1]) throw new Error("--root requires a path.");
      options.root = argv[++i];
    } else if (arg === "--help" || arg === "-h") {
      options.help = true;
    } else if (arg.startsWith("-")) {
      throw new Error(`Unknown option: ${arg}`);
    } else if (options.version === null) {
      options.version = arg;
    } else {
      throw new Error(`Unexpected extra argument: ${arg}`);
    }
  }
  return options;
}

const USAGE =
  "Usage: node .github/scripts/sync-skill-versions.mjs [<version> | --from-tag] [--include-prerelease] [--check] [--root <dir>]\n";

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  try {
    const options = parseCliArgs(process.argv.slice(2));
    if (options.help) {
      process.stdout.write(USAGE);
    } else {
      const target = options.version
        ? normalizeVersion(options.version)
        : resolveLatestGitTagVersion(options.root, { includePrerelease: options.includePrerelease });
      const result = await syncSkillVersions(options.root, target, { check: options.check });
      if (options.check) {
        if (result.updated.length > 0) {
          console.error(`Version drift detected (expected ${result.version}):\n  ${result.updated.join("\n  ")}`);
          process.exitCode = 1;
        } else {
          console.log(`All plugin and skill versions match ${result.version}.`);
        }
      } else if (result.updated.length === 0) {
        console.log(`All plugin and skill versions are already ${result.version}.`);
      } else {
        console.log(`Synchronized ${result.updated.length} file(s) to ${result.version}:`);
        for (const rel of result.updated) {
          console.log(`  - ${rel}`);
        }
      }
    }
  } catch (error) {
    console.error(error.message);
    process.exitCode = 1;
  }
}
