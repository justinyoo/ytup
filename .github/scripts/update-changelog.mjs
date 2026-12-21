#!/usr/bin/env node
// @ts-check
/**
 * Updates CHANGELOG.md (Keep a Changelog format) for a released Git tag.
 *
 * Uses GitHub's generated release notes (categorized by .github/release.yml PR labels)
 * with a fallback to first-parent commit subjects when a release has no PR entries.
 */
import { execFileSync } from "node:child_process";
import { readFileSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { selectPreviousReleaseTag } from "./release-notes.mjs";

const CATEGORY_MAP = new Map([
  ["new features", "Added"],
  ["added", "Added"],
  ["bug fixes", "Fixed"],
  ["fixed", "Fixed"],
  ["documentation", "Documentation"],
  ["maintenance", "Changed"],
  ["changed", "Changed"],
  ["other changes", "Changed"],
  ["dependencies", "Dependencies"],
  ["security", "Security"],
  ["deprecated", "Deprecated"],
  ["removed", "Removed"],
]);

const SECTION_ORDER = [
  "Added",
  "Changed",
  "Deprecated",
  "Removed",
  "Fixed",
  "Security",
  "Documentation",
  "Dependencies",
];

const PR_BULLET_RE = /^\*\s+(.+?)\s+by\s+@[^\s]+\s+in\s+(https:\/\/github\.com\/[^/\s]+\/[^/\s]+\/pull\/(\d+))\s*$/;
const GENERIC_BULLET_RE = /^[-*]\s+(.+?)\s*$/;

/**
 * Formats a GitHub generated-notes bullet into a Keep a Changelog bullet.
 *
 * @param {string} line
 * @returns {string | null}
 */
export function formatReleaseNoteBullet(line) {
  const trimmed = line.trim();
  const prMatch = PR_BULLET_RE.exec(trimmed);
  if (prMatch) {
    const [, title, url, number] = prMatch;
    return `- ${title.trim()} ([#${number}](${url}))`;
  }
  const genericMatch = GENERIC_BULLET_RE.exec(trimmed);
  if (genericMatch) {
    return `- ${genericMatch[1].trim()}`;
  }
  return null;
}

/**
 * Parses GitHub `releases/generate-notes` Markdown into ordered Keep a Changelog sections.
 *
 * @param {string} generatedNotes
 * @returns {Array<{ heading: string, items: string[] }>}
 */
export function parseGeneratedNotes(generatedNotes) {
  if (!generatedNotes || !generatedNotes.trim()) {
    return [];
  }

  /** @type {Map<string, string[]>} */
  const grouped = new Map();
  let currentHeading = null;
  let ignoreSection = false;

  for (const rawLine of generatedNotes.replace(/\r\n/g, "\n").split("\n")) {
    const line = rawLine.trim();
    if (!line || line.startsWith("<!--") || line.startsWith("**Full Changelog**:")) {
      continue;
    }

    if (line.startsWith("## ")) {
      const h2 = line.slice(3).trim().toLowerCase();
      ignoreSection = h2 === "new contributors";
      currentHeading = null;
      continue;
    }

    if (ignoreSection) {
      continue;
    }

    if (line.startsWith("### ")) {
      const rawCategory = line.slice(4).trim().toLowerCase();
      currentHeading = CATEGORY_MAP.get(rawCategory) ?? "Changed";
      continue;
    }

    const formatted = formatReleaseNoteBullet(line);
    if (formatted) {
      const target = currentHeading ?? "Changed";
      if (!grouped.has(target)) {
        grouped.set(target, []);
      }
      grouped.get(target).push(formatted);
    }
  }

  return SECTION_ORDER
    .filter((heading) => grouped.has(heading) && grouped.get(heading).length > 0)
    .map((heading) => ({ heading, items: grouped.get(heading) }));
}

/**
 * Renders a Keep a Changelog version section.
 *
 * @param {{
 *   version: string,
 *   date: string,
 *   sections: Array<{ heading: string, items: string[] }>,
 *   commits?: Array<{ sha: string, shortSha: string, subject: string }>,
 *   repo?: string,
 * }} opts
 * @returns {string}
 */
export function renderVersionSection({ version, date, sections, commits = [], repo = "justinyoo/ytup" }) {
  let effectiveSections = sections;
  if (effectiveSections.length === 0 && commits.length > 0) {
    const filtered = commits.filter((c) => !/^chore:\s+sync skill and plugin versions to /i.test(c.subject));
    const list = filtered.length > 0 ? filtered : commits;
    effectiveSections = [
      {
        heading: "Changed",
        items: list.map((c) => `- ${c.subject} ([\`${c.shortSha}\`](https://github.com/${repo}/commit/${c.sha}))`),
      },
    ];
  }

  const lines = [`## [${version}] - ${date}`];
  for (const section of effectiveSections) {
    lines.push("", `### ${section.heading}`, "");
    for (const item of section.items) {
      lines.push(item);
    }
  }
  return lines.join("\n");
}

function escapeRegExp(value) {
  return value.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

/**
 * Inserts or replaces a release section in CHANGELOG.md and updates reference links.
 *
 * @param {string} existingContent
 * @param {{
 *   repo: string,
 *   tag: string,
 *   prevTag?: string | null,
 *   date: string,
 *   generatedNotes?: string,
 *   commits?: Array<{ sha: string, shortSha: string, subject: string }>,
 * }} opts
 * @returns {string}
 */
export function updateChangelogContent(existingContent, { repo, tag, prevTag = null, date, generatedNotes = "", commits = [] }) {
  const normalized = existingContent.replace(/\r\n/g, "\n");
  const version = tag.replace(/^v/, "");
  const sections = parseGeneratedNotes(generatedNotes);
  const renderedSection = renderVersionSection({ version, date, sections, commits, repo });

  const unreleasedHeader = "## [Unreleased]";
  const unreleasedIdx = normalized.indexOf(unreleasedHeader);
  if (unreleasedIdx === -1) {
    throw new Error("CHANGELOG.md is missing the '## [Unreleased]' section.");
  }

  // Split body and trailing reference link definitions (`[label]: https://...`).
  const linkBlockRe = /\n(\[[^\]]+\]:\s+https?:\/\/[^\n]+(?:\n\[[^\]]+\]:\s+https?:\/\/[^\n]+)*)\s*$/;
  const linkMatch = linkBlockRe.exec(normalized);
  let body = linkMatch ? normalized.slice(0, linkMatch.index) : normalized.trimEnd();
  const existingLinks = linkMatch ? linkMatch[1].split("\n") : [];

  // Replace existing version section in place (idempotent) or insert directly after `## [Unreleased]`.
  const sectionPattern = new RegExp(
    `(^|\\n)## \\[${escapeRegExp(version)}\\][^\\n]*(?:\\n(?!## \\[)[^\\n]*)*`,
  );
  if (sectionPattern.test(body)) {
    body = body.replace(sectionPattern, (match, prefix) => `${prefix}${renderedSection}\n`);
  } else {
    const afterUnreleased = body.indexOf("\n", unreleasedIdx);
    const insertPos = afterUnreleased === -1 ? body.length : afterUnreleased + 1;
    const before = body.slice(0, insertPos).trimEnd();
    const after = body.slice(insertPos).replace(/^\n+/, "");
    body = after
      ? `${before}\n\n${renderedSection}\n\n${after}`
      : `${before}\n\n${renderedSection}`;
  }
  body = body.trimEnd();

  // Build updated reference links while preserving existing older release links.
  /** @type {Map<string, string>} */
  const linkMap = new Map();
  for (const line of existingLinks) {
    const m = /^\[([^\]]+)\]:\s+(\S+)$/.exec(line.trim());
    if (m) {
      linkMap.set(m[1], m[2]);
    }
  }

  const versionUrl = prevTag
    ? `https://github.com/${repo}/compare/${prevTag}...${tag}`
    : `https://github.com/${repo}/releases/tag/${tag}`;

  // Collect all version headings in document order to keep link definitions synchronized.
  const headingVersions = [];
  for (const match of body.matchAll(/^## \[([^\]]+)\]/gm)) {
    if (match[1] !== "Unreleased") {
      headingVersions.push(match[1]);
    }
  }

  const latestTag = headingVersions.length > 0 ? `v${headingVersions[0]}` : tag;
  const orderedLinkLines = [];
  orderedLinkLines.push(`[Unreleased]: https://github.com/${repo}/compare/${latestTag}...HEAD`);

  linkMap.set(version, versionUrl);
  for (const headingVersion of headingVersions) {
    const url = linkMap.get(headingVersion);
    if (url) {
      orderedLinkLines.push(`[${headingVersion}]: ${url}`);
    }
  }

  return `${body}\n\n${orderedLinkLines.join("\n")}\n`;
}

function runCommand(command, args) {
  return execFileSync(command, args, { encoding: "utf8" });
}

function fetchReleases(repo) {
  const out = runCommand("gh", ["api", `repos/${repo}/releases`, "--paginate", "--slurp"]);
  return JSON.parse(out).flat();
}

function fetchReleaseDate(releases, tag) {
  const match = releases.find((rel) => rel.tag_name === tag);
  const stamp = match?.published_at || match?.created_at;
  if (typeof stamp === "string" && /^\d{4}-\d{2}-\d{2}/.test(stamp)) {
    return stamp.slice(0, 10);
  }
  return new Date().toISOString().slice(0, 10);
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

function parseCliArgs(argv) {
  const opts = {
    repo: process.env.GITHUB_REPOSITORY || "justinyoo/ytup",
    tag: null,
    prevTag: undefined,
    date: null,
    notesFile: null,
    changelog: path.resolve("CHANGELOG.md"),
    dryRun: false,
  };
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === "--repo") opts.repo = argv[++i];
    else if (arg === "--tag") opts.tag = argv[++i];
    else if (arg === "--prev-tag") opts.prevTag = argv[++i];
    else if (arg === "--date") opts.date = argv[++i];
    else if (arg === "--notes-file") opts.notesFile = path.resolve(argv[++i]);
    else if (arg === "--changelog") opts.changelog = path.resolve(argv[++i]);
    else if (arg === "--dry-run") opts.dryRun = true;
    else throw new Error(`Unknown argument: ${arg}`);
  }
  if (!opts.tag) {
    throw new Error("Missing required argument: --tag <tag>");
  }
  return opts;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const opts = parseCliArgs(process.argv.slice(2));
  let releases = null;
  let prevTag = opts.prevTag;
  if (prevTag === "none") {
    prevTag = null;
  } else if (prevTag === undefined) {
    releases = fetchReleases(opts.repo);
    prevTag = selectPreviousReleaseTag(releases, opts.tag);
  }

  const date = opts.date || fetchReleaseDate(releases ?? fetchReleases(opts.repo), opts.tag);
  const generatedNotes = opts.notesFile
    ? readFileSync(opts.notesFile, "utf8")
    : fetchGeneratedNotes(opts.repo, opts.tag, prevTag);
  const commits = readCommits(opts.tag, prevTag);

  const existing = readFileSync(opts.changelog, "utf8");
  const updated = updateChangelogContent(existing, {
    repo: opts.repo,
    tag: opts.tag,
    prevTag,
    date,
    generatedNotes,
    commits,
  });

  if (opts.dryRun) {
    process.stdout.write(updated);
  } else {
    writeFileSync(opts.changelog, updated, "utf8");
  }
}
