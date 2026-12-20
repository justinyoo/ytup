import { execFileSync } from "node:child_process";
import crypto from "node:crypto";
import { existsSync, readdirSync, readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const SEMVER_RE = /^v?(\d+)\.(\d+)\.(\d+)(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$/;

export function parseSemver(tag) {
  const match = SEMVER_RE.exec(tag.trim());
  if (!match) {
    return null;
  }
  return {
    major: Number.parseInt(match[1], 10),
    minor: Number.parseInt(match[2], 10),
    patch: Number.parseInt(match[3], 10),
    prerelease: match[4] ? match[4].split(".") : [],
  };
}

export function compareSemver(aTag, bTag) {
  const a = parseSemver(aTag);
  const b = parseSemver(bTag);
  if (!a || !b) {
    return aTag.localeCompare(bTag);
  }
  if (a.major !== b.major) return a.major - b.major;
  if (a.minor !== b.minor) return a.minor - b.minor;
  if (a.patch !== b.patch) return a.patch - b.patch;

  if (a.prerelease.length === 0 && b.prerelease.length === 0) return 0;
  if (a.prerelease.length === 0) return 1;
  if (b.prerelease.length === 0) return -1;

  const len = Math.max(a.prerelease.length, b.prerelease.length);
  for (let i = 0; i < len; i++) {
    const ai = a.prerelease[i];
    const bi = b.prerelease[i];
    if (ai === undefined) return -1;
    if (bi === undefined) return 1;
    const aNum = /^\d+$/.test(ai);
    const bNum = /^\d+$/.test(bi);
    if (aNum && bNum) {
      const diff = Number.parseInt(ai, 10) - Number.parseInt(bi, 10);
      if (diff !== 0) return diff;
    } else if (aNum !== bNum) {
      return aNum ? -1 : 1;
    } else if (ai !== bi) {
      return ai < bi ? -1 : 1;
    }
  }
  return 0;
}

export function selectPreviousReleaseTag(releases, currentTag) {
  const current = parseSemver(currentTag);
  const currentIsPrerelease = current ? current.prerelease.length > 0 : currentTag.includes("-");

  const candidates = releases
    .filter((rel) => !rel.draft && rel.tag_name !== currentTag)
    .filter((rel) => currentIsPrerelease || !rel.prerelease)
    .filter((rel) => parseSemver(rel.tag_name) !== null)
    .filter((rel) => compareSemver(rel.tag_name, currentTag) < 0)
    .sort((a, b) => compareSemver(b.tag_name, a.tag_name));

  return candidates.length > 0 ? candidates[0].tag_name : null;
}

export function renderReleaseNotes({
  repo,
  tag,
  prevTag = null,
  includeNpm = true,
  generatedNotes = "",
  commits = [],
  checksums = [],
}) {
  const version = tag.replace(/^v/, "");
  const sections = [];

  // 1. Install
  const installLines = ["## Install", ""];
  if (includeNpm) {
    installLines.push(
      `- **npm (Node.js 22+, no .NET required)**: [\`@ytup/cli\` ${version} on npmjs.com](https://www.npmjs.com/package/@ytup/cli/v/${version})`,
      `- **.NET tool**: [\`ytup\` ${version} on nuget.org](https://www.nuget.org/packages/ytup/${version})`,
      "",
      "```bash",
      "# Using npm (Node.js 22+)",
      `npm install --global @ytup/cli@${version}`,
      `npx @ytup/cli@${version} --help`,
      "",
      "# Using .NET (.NET 10 SDK+)",
      `dotnet tool install --global ytup --version ${version}`,
      `dotnet tool update --global ytup --version ${version}`,
      "```",
      "",
      "Both installation methods provide the `ytup` command and share `~/.ytup`.",
    );
  } else {
    installLines.push(
      `- **.NET tool**: [\`ytup\` ${version} on nuget.org](https://www.nuget.org/packages/ytup/${version})`,
      "",
      "```bash",
      `dotnet tool install --global ytup --version ${version}`,
      `dotnet tool update --global ytup --version ${version}`,
      "```",
    );
  }
  sections.push(installLines.join("\n"));

  // 2. What's Changed (GitHub generated notes using .github/release.yml)
  const trimmedGenerated = generatedNotes.trim();
  if (trimmedGenerated) {
    sections.push(trimmedGenerated);
  }

  // 3. Commits
  if (commits.length > 0) {
    const noun = commits.length === 1 ? "commit" : "commits";
    const scope = prevTag ? `since ${prevTag}` : `in ${tag}`;
    const commitLines = [
      "## Commits",
      "",
      "<details>",
      `<summary>${commits.length} ${noun} ${scope}</summary>`,
      "",
      ...commits.map((c) => `- ${c.subject} ([\`${c.shortSha}\`](https://github.com/${repo}/commit/${c.sha}))`),
      "",
      "</details>",
    ];
    sections.push(commitLines.join("\n"));
  }

  // 4. Verification
  const verifyLines = [
    "## Verification",
    "",
    "Verify the GitHub build provenance attestation for any downloaded `.nupkg`:",
    "",
    "```bash",
    `gh attestation verify ytup.${version}.nupkg --repo ${repo}`,
    "```",
  ];
  if (includeNpm) {
    verifyLines.push(
      "",
      "The npm packages include Sigstore provenance attestations (verify with `npm audit signatures`).",
    );
  }
  if (checksums.length > 0) {
    const fileNoun = checksums.length === 1 ? "file" : "files";
    verifyLines.push(
      "",
      "<details>",
      `<summary>SHA-256 checksums (${checksums.length} ${fileNoun})</summary>`,
      "",
      "```text",
      ...checksums.map((entry) => `${entry.sha256}  ${entry.name}`),
      "```",
      "",
      "</details>",
    );
  }
  sections.push(verifyLines.join("\n"));

  return `${sections.join("\n\n")}\n`;
}

function runCommand(command, args) {
  return execFileSync(command, args, { encoding: "utf8" });
}

function fetchReleases(repo) {
  const out = runCommand("gh", ["api", `repos/${repo}/releases`, "--paginate", "--slurp"]);
  return JSON.parse(out).flat();
}

function fetchGeneratedNotes(repo, tag, prevTag) {
  const args = ["api", `repos/${repo}/releases/generate-notes`, "-X", "POST", "-f", `tag_name=${tag}`];
  if (prevTag) {
    args.push("-f", `previous_tag_name=${prevTag}`);
  }
  args.push("--jq", ".body");
  return runCommand("gh", args);
}

function readCommits(tag, prevTag) {
  const range = prevTag ? `${prevTag}..${tag}` : tag;
  const out = runCommand("git", ["log", "--first-parent", range, "--pretty=format:%H%x1f%h%x1f%s"]);
  if (!out.trim()) {
    return [];
  }
  return out
    .trim()
    .split("\n")
    .map((line) => {
      const [sha, shortSha, ...rest] = line.split("\x1f");
      return { sha, shortSha, subject: rest.join("\x1f") };
    });
}

function computeChecksumsFromDir(assetsDir) {
  if (!assetsDir || !existsSync(assetsDir)) {
    return [];
  }
  const files = readdirSync(assetsDir)
    .filter((name) => name.endsWith(".nupkg"))
    .sort((a, b) => a.localeCompare(b));
  return files.map((name) => {
    const sha256 = crypto.createHash("sha256").update(readFileSync(path.join(assetsDir, name))).digest("hex");
    return { name, sha256 };
  });
}

function fetchChecksumsFromRelease(repo, tag) {
  const out = runCommand("gh", [
    "api",
    `repos/${repo}/releases/tags/${tag}`,
    "--jq",
    "[.assets[] | {name, digest}]",
  ]);
  const assets = JSON.parse(out);
  return assets
    .filter((a) => typeof a.digest === "string" && a.digest.startsWith("sha256:"))
    .map((a) => ({ name: a.name, sha256: a.digest.slice("sha256:".length) }))
    .sort((a, b) => a.name.localeCompare(b.name));
}

function parseCliArgs(argv) {
  const opts = {
    repo: process.env.GITHUB_REPOSITORY || "justinyoo/ytup",
    tag: null,
    prevTag: undefined,
    includeNpm: true,
    assetsDir: null,
    fromRelease: false,
    output: null,
  };
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === "--repo") opts.repo = argv[++i];
    else if (arg === "--tag") opts.tag = argv[++i];
    else if (arg === "--prev-tag") opts.prevTag = argv[++i];
    else if (arg === "--no-npm") opts.includeNpm = false;
    else if (arg === "--include-npm") opts.includeNpm = true;
    else if (arg === "--assets-dir") opts.assetsDir = path.resolve(argv[++i]);
    else if (arg === "--from-release") opts.fromRelease = true;
    else if (arg === "--output") opts.output = path.resolve(argv[++i]);
    else throw new Error(`Unknown argument: ${arg}`);
  }
  if (!opts.tag) {
    throw new Error("Missing required argument: --tag <tag>");
  }
  return opts;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const opts = parseCliArgs(process.argv.slice(2));
  let prevTag = opts.prevTag;
  if (prevTag === "none") {
    prevTag = null;
  } else if (prevTag === undefined) {
    prevTag = selectPreviousReleaseTag(fetchReleases(opts.repo), opts.tag);
  }

  const generatedNotes = fetchGeneratedNotes(opts.repo, opts.tag, prevTag);
  const commits = readCommits(opts.tag, prevTag);
  const checksums = opts.fromRelease
    ? fetchChecksumsFromRelease(opts.repo, opts.tag)
    : computeChecksumsFromDir(opts.assetsDir);

  const markdown = renderReleaseNotes({
    repo: opts.repo,
    tag: opts.tag,
    prevTag,
    includeNpm: opts.includeNpm,
    generatedNotes,
    commits,
    checksums,
  });

  if (opts.output) {
    writeFileSync(opts.output, markdown, "utf8");
  } else {
    process.stdout.write(markdown);
  }
}
