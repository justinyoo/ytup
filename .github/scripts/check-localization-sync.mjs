#!/usr/bin/env node
// @ts-check
/**
 * Deterministic localization drift checker and SHA-256 baseline state helper for ytup.
 *
 * Implements the `.github/skills/localizations/SKILL.md` source-baseline contract:
 * - Discovers target locales from `.github/skills/localizations/rules/*.md`.
 * - Maps canonical English sources (README.md, docs/**, skills/**\/README.md, website home files)
 *   to their localized counterparts.
 * - Normalizes CRLF/CR -> LF before computing lowercase UTF-8 SHA-256 digests.
 * - Records `source_commit` only when `HEAD:<source>` matches the current source digest.
 */
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { existsSync } from "node:fs";
import { mkdir, readFile, readdir, writeFile } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

const RULES_REL_DIR = path.join(".github", "skills", "localizations", "rules");
const STATE_REL_DIR = path.join(".github", "localization-state");

/**
 * Normalizes CRLF and CR line endings to LF without trimming or modifying other characters.
 *
 * @param {string} text
 * @returns {string}
 */
export function normalizeText(text) {
  return text.replace(/\r\n/g, "\n").replace(/\r/g, "\n");
}

/**
 * Computes lowercase SHA-256 hex digest of LF-normalized UTF-8 text.
 *
 * @param {string} text
 * @returns {string}
 */
export function sha256Normalized(text) {
  return createHash("sha256").update(normalizeText(text), "utf8").digest("hex");
}

/**
 * Discovers supported target locales from `.github/skills/localizations/rules/*.md`.
 *
 * @param {string} repoRoot
 * @returns {Promise<string[]>}
 */
export async function discoverSupportedLocales(repoRoot) {
  const rulesDir = path.join(repoRoot, RULES_REL_DIR);
  if (!existsSync(rulesDir)) {
    throw new Error(`Localization rules directory not found: ${RULES_REL_DIR}`);
  }
  const entries = await readdir(rulesDir, { withFileTypes: true });
  return entries
    .filter((entry) => entry.isFile() && entry.name.endsWith(".md"))
    .map((entry) => entry.name.slice(0, -".md".length))
    .sort();
}

/**
 * Maps a canonical English repository-relative POSIX path to its localized target path.
 *
 * @param {string} sourcePath
 * @param {string} locale
 * @returns {string}
 */
export function mapSourceToLocalizedPath(sourcePath, locale) {
  if (sourcePath === "README.md") {
    return `README.${locale}.md`;
  }
  if (sourcePath.startsWith("docs/")) {
    return `docs/${locale}/${sourcePath.slice("docs/".length)}`;
  }
  if (sourcePath === "skills/README.md") {
    return `skills/README.${locale}.md`;
  }
  const skillReadme = sourcePath.match(/^skills\/([^/]+)\/README\.md$/);
  if (skillReadme) {
    return `skills/${skillReadme[1]}/README.${locale}.md`;
  }
  if (sourcePath === "website/src/content/docs/index.mdx") {
    return `website/src/content/docs/${locale}/index.mdx`;
  }
  if (sourcePath === "website/src/content/docs/privacy.mdx") {
    return `website/src/content/docs/${locale}/privacy.mdx`;
  }
  if (sourcePath === "website/src/data/home/root.js") {
    return `website/src/data/home/${locale}.js`;
  }
  throw new Error(`Unsupported canonical localization source path: ${sourcePath}`);
}

/**
 * Recursively collects canonical English Markdown files under `docs/`, skipping locale folders.
 *
 * @param {string} dir
 * @param {string} docsRoot
 * @param {Set<string>} localeSet
 * @returns {Promise<string[]>}
 */
async function collectEnglishDocs(dir, docsRoot, localeSet) {
  const entries = await readdir(dir, { withFileTypes: true });
  /** @type {string[]} */
  const results = [];
  for (const entry of entries) {
    if (entry.name.startsWith(".") || entry.name.startsWith("_")) continue;
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      const isTopLevelLocale = dir === docsRoot && localeSet.has(entry.name);
      if (isTopLevelLocale) continue;
      results.push(...(await collectEnglishDocs(full, docsRoot, localeSet)));
    } else if (entry.isFile() && entry.name.endsWith(".md")) {
      const rel = path.relative(docsRoot, full).split(path.sep).join("/");
      results.push(`docs/${rel}`);
    }
  }
  return results.sort();
}

/**
 * Recursively collects localized Markdown files under `docs/<locale>/`.
 *
 * @param {string} dir
 * @param {string} localeDocsRoot
 * @returns {Promise<string[]>}
 */
async function collectLocaleDocs(dir, localeDocsRoot) {
  if (!existsSync(dir)) return [];
  const entries = await readdir(dir, { withFileTypes: true });
  /** @type {string[]} */
  const results = [];
  for (const entry of entries) {
    if (entry.name.startsWith(".") || entry.name.startsWith("_")) continue;
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      results.push(...(await collectLocaleDocs(full, localeDocsRoot)));
    } else if (entry.isFile() && entry.name.endsWith(".md")) {
      const rel = path.relative(localeDocsRoot, full).split(path.sep).join("/");
      results.push(`docs/${rel}`);
    }
  }
  return results.sort();
}

/**
 * Discovers all canonical English source files in scope for ytup localization.
 *
 * @param {string} repoRoot
 * @param {string[]} supportedLocales
 * @returns {Promise<string[]>}
 */
export async function discoverSourceFiles(repoRoot, supportedLocales) {
  const localeSet = new Set(supportedLocales);
  /** @type {string[]} */
  const sources = [];

  if (existsSync(path.join(repoRoot, "README.md"))) {
    sources.push("README.md");
  }

  const docsRoot = path.join(repoRoot, "docs");
  if (existsSync(docsRoot)) {
    sources.push(...(await collectEnglishDocs(docsRoot, docsRoot, localeSet)));
  }

  const skillsRoot = path.join(repoRoot, "skills");
  if (existsSync(skillsRoot)) {
    if (existsSync(path.join(skillsRoot, "README.md"))) {
      sources.push("skills/README.md");
    }
    const entries = await readdir(skillsRoot, { withFileTypes: true });
    for (const entry of entries.sort((a, b) => a.name.localeCompare(b.name))) {
      if (!entry.isDirectory()) continue;
      if (
        existsSync(path.join(skillsRoot, entry.name, "SKILL.md")) &&
        existsSync(path.join(skillsRoot, entry.name, "README.md"))
      ) {
        sources.push(`skills/${entry.name}/README.md`);
      }
    }
  }

  if (existsSync(path.join(repoRoot, "website/src/content/docs/index.mdx"))) {
    sources.push("website/src/content/docs/index.mdx");
  }
  if (existsSync(path.join(repoRoot, "website/src/content/docs/privacy.mdx"))) {
    sources.push("website/src/content/docs/privacy.mdx");
  }
  if (existsSync(path.join(repoRoot, "website/src/data/home/root.js"))) {
    sources.push("website/src/data/home/root.js");
  }

  return sources.sort();
}

/**
 * Resolves `HEAD` commit SHA if and only if `HEAD:<sourcePath>` matches `expectedHash`.
 *
 * @param {string} repoRoot
 * @param {string} sourcePath
 * @param {string} expectedHash
 * @returns {string | null}
 */
export function resolveMatchingHeadCommit(repoRoot, sourcePath, expectedHash) {
  try {
    const head = execFileSync("git", ["--no-pager", "rev-parse", "HEAD"], {
      cwd: repoRoot,
      encoding: "utf8",
      stdio: ["ignore", "pipe", "ignore"],
    }).trim();
    if (!/^[a-f0-9]{40,64}$/.test(head)) return null;

    const committedContent = execFileSync(
      "git",
      ["--no-pager", "show", `${head}:${sourcePath}`],
      {
        cwd: repoRoot,
        encoding: "utf8",
        stdio: ["ignore", "pipe", "ignore"],
        maxBuffer: 10 * 1024 * 1024,
      },
    );
    return sha256Normalized(committedContent) === expectedHash ? head : null;
  } catch {
    return null;
  }
}

/**
 * Reads and validates `.github/localization-state/<locale>.json`.
 *
 * @param {string} repoRoot
 * @param {string} locale
 * @returns {Promise<{ exists: boolean; malformed: string | null; data: { version: 1; files: Record<string, { source_commit: string | null; source_sha256: string; localized_sha256: string }> } | null }>}
 */
export async function loadLocaleState(repoRoot, locale) {
  const statePath = path.join(repoRoot, STATE_REL_DIR, `${locale}.json`);
  if (!existsSync(statePath)) {
    return { exists: false, malformed: null, data: null };
  }
  try {
    const raw = await readFile(statePath, "utf8");
    const parsed = JSON.parse(raw);
    if (!parsed || typeof parsed !== "object" || parsed.version !== 1 || !parsed.files || typeof parsed.files !== "object" || Array.isArray(parsed.files)) {
      return {
        exists: true,
        malformed: `${STATE_REL_DIR}/${locale}.json: expected { "version": 1, "files": { ... } }`,
        data: null,
      };
    }
    return { exists: true, malformed: null, data: parsed };
  } catch (error) {
    return {
      exists: true,
      malformed: `${STATE_REL_DIR}/${locale}.json: ${error instanceof Error ? error.message : String(error)}`,
      data: null,
    };
  }
}

/**
 * Audits localization sync status across the requested locales.
 *
 * @param {string} repoRoot
 * @param {{ locales?: string[] }} [options]
 */
export async function checkLocalizationSync(repoRoot, options = {}) {
  const supportedLocales = await discoverSupportedLocales(repoRoot);
  const targetLocales = options.locales?.length
    ? options.locales.filter((loc) => {
        if (!supportedLocales.includes(loc)) {
          throw new Error(`Unsupported locale '${loc}'. Supported: ${supportedLocales.join(", ")}`);
        }
        return true;
      })
    : supportedLocales;

  const sourceFiles = await discoverSourceFiles(repoRoot, supportedLocales);
  const sourceSet = new Set(sourceFiles);

  /** @type {Map<string, string>} */
  const sourceHashes = new Map();
  for (const sourcePath of sourceFiles) {
    const content = await readFile(path.join(repoRoot, sourcePath), "utf8");
    sourceHashes.set(sourcePath, sha256Normalized(content));
  }

  /** @type {Array<{
   *   locale: string;
   *   malformedState: string | null;
   *   inSync: string[];
   *   missing: Array<{ source: string; localized: string }>;
   *   missingState: Array<{ source: string; localized: string }>;
   *   stale: Array<{ source: string; localized: string; source_commit: string | null; recorded_source_sha256: string; current_source_sha256: string }>;
   *   humanEdited: Array<{ source: string; localized: string; recorded_localized_sha256: string; current_localized_sha256: string }>;
   *   orphaned: Array<{ source: string; localized: string; reason: string }>;
   * }>} */
  const results = [];

  for (const locale of targetLocales) {
    const state = await loadLocaleState(repoRoot, locale);
    const localeReport = {
      locale,
      malformedState: state.malformed,
      inSync: /** @type {string[]} */ ([]),
      missing: /** @type {Array<{ source: string; localized: string }>} */ ([]),
      missingState: /** @type {Array<{ source: string; localized: string }>} */ ([]),
      stale: /** @type {Array<{ source: string; localized: string; source_commit: string | null; recorded_source_sha256: string; current_source_sha256: string }>} */ ([]),
      humanEdited: /** @type {Array<{ source: string; localized: string; recorded_localized_sha256: string; current_localized_sha256: string }>} */ ([]),
      orphaned: /** @type {Array<{ source: string; localized: string; reason: string }>} */ ([]),
    };

    if (state.malformed) {
      results.push(localeReport);
      continue;
    }

    const stateFiles = state.data?.files ?? {};

    for (const sourcePath of sourceFiles) {
      const localizedPath = mapSourceToLocalizedPath(sourcePath, locale);
      const localizedFull = path.join(repoRoot, localizedPath);

      if (!existsSync(localizedFull)) {
        localeReport.missing.push({ source: sourcePath, localized: localizedPath });
        continue;
      }

      const entry = stateFiles[sourcePath];
      if (!entry) {
        localeReport.missingState.push({ source: sourcePath, localized: localizedPath });
        continue;
      }

      const currentSourceHash = /** @type {string} */ (sourceHashes.get(sourcePath));
      const currentLocalizedHash = sha256Normalized(await readFile(localizedFull, "utf8"));
      const sourceChanged = entry.source_sha256 !== currentSourceHash;
      const localizedChanged = entry.localized_sha256 !== currentLocalizedHash;

      if (sourceChanged) {
        localeReport.stale.push({
          source: sourcePath,
          localized: localizedPath,
          source_commit: entry.source_commit ?? null,
          recorded_source_sha256: entry.source_sha256,
          current_source_sha256: currentSourceHash,
        });
      }
      if (localizedChanged) {
        localeReport.humanEdited.push({
          source: sourcePath,
          localized: localizedPath,
          recorded_localized_sha256: entry.localized_sha256,
          current_localized_sha256: currentLocalizedHash,
        });
      }
      if (!sourceChanged && !localizedChanged) {
        localeReport.inSync.push(sourcePath);
      }
    }

    // Detect orphaned state entries whose canonical English source was deleted
    for (const recordedSource of Object.keys(stateFiles).sort()) {
      if (!sourceSet.has(recordedSource)) {
        localeReport.orphaned.push({
          source: recordedSource,
          localized: mapSourceToLocalizedPath(recordedSource, locale),
          reason: "state entry has no matching English source",
        });
      }
    }

    // Detect orphaned localized docs under docs/<locale>/ whose English counterpart was deleted
    const localeDocsRoot = path.join(repoRoot, "docs", locale);
    const localizedDocSources = await collectLocaleDocs(localeDocsRoot, localeDocsRoot);
    for (const impliedSource of localizedDocSources) {
      if (!sourceSet.has(impliedSource) && !localeReport.orphaned.some((o) => o.source === impliedSource)) {
        localeReport.orphaned.push({
          source: impliedSource,
          localized: mapSourceToLocalizedPath(impliedSource, locale),
          reason: "localized doc exists without English source",
        });
      }
    }

    results.push(localeReport);
  }

  const hasIssues = results.some(
    (r) =>
      r.malformedState !== null ||
      r.missing.length > 0 ||
      r.missingState.length > 0 ||
      r.stale.length > 0 ||
      r.humanEdited.length > 0 ||
      r.orphaned.length > 0,
  );

  return {
    sourceCount: sourceFiles.length,
    locales: results,
    hasIssues,
  };
}

/**
 * Writes `.github/localization-state/<locale>.json` for all existing source+localized pairs.
 * Refuses to overwrite malformed state files.
 *
 * @param {string} repoRoot
 * @param {{ locales?: string[]; prune?: boolean }} [options]
 */
export async function writeLocaleStates(repoRoot, options = {}) {
  const supportedLocales = await discoverSupportedLocales(repoRoot);
  const targetLocales = options.locales?.length ? options.locales : supportedLocales;
  const sourceFiles = await discoverSourceFiles(repoRoot, supportedLocales);

  await mkdir(path.join(repoRoot, STATE_REL_DIR), { recursive: true });

  /** @type {Array<{ locale: string; recorded: number; skippedMissing: number; stateFile: string }>} */
  const written = [];

  for (const locale of targetLocales) {
    if (!supportedLocales.includes(locale)) {
      throw new Error(`Unsupported locale '${locale}'. Supported: ${supportedLocales.join(", ")}`);
    }
    const existing = await loadLocaleState(repoRoot, locale);
    if (existing.malformed) {
      throw new Error(`Refusing to overwrite malformed state file: ${existing.malformed}`);
    }

    /** @type {Record<string, { source_commit: string | null; source_sha256: string; localized_sha256: string }>} */
    const nextFiles = options.prune ? {} : { ...(existing.data?.files ?? {}) };
    let recorded = 0;
    let skippedMissing = 0;

    for (const sourcePath of sourceFiles) {
      const localizedPath = mapSourceToLocalizedPath(sourcePath, locale);
      const localizedFull = path.join(repoRoot, localizedPath);
      if (!existsSync(localizedFull)) {
        skippedMissing += 1;
        continue;
      }

      const sourceRaw = await readFile(path.join(repoRoot, sourcePath), "utf8");
      const localizedRaw = await readFile(localizedFull, "utf8");
      const sourceHash = sha256Normalized(sourceRaw);
      const localizedHash = sha256Normalized(localizedRaw);
      const sourceCommit = resolveMatchingHeadCommit(repoRoot, sourcePath, sourceHash);

      nextFiles[sourcePath] = {
        source_commit: sourceCommit,
        source_sha256: sourceHash,
        localized_sha256: localizedHash,
      };
      recorded += 1;
    }

    const sortedFiles = Object.fromEntries(
      Object.keys(nextFiles)
        .sort()
        .map((key) => [key, nextFiles[key]]),
    );

    const stateRel = path.join(STATE_REL_DIR, `${locale}.json`).split(path.sep).join("/");
    await writeFile(
      path.join(repoRoot, stateRel),
      `${JSON.stringify({ version: 1, files: sortedFiles }, null, 2)}\n`,
      "utf8",
    );
    written.push({ locale, recorded, skippedMissing, stateFile: stateRel });
  }

  return written;
}

/**
 * Formats a sync report as GitHub-flavored Markdown (ideal for `GITHUB_STEP_SUMMARY`).
 *
 * @param {Awaited<ReturnType<typeof checkLocalizationSync>>} report
 * @returns {string}
 */
export function formatMarkdownSummary(report) {
  const lines = [
    "## Localization Sync Status",
    "",
    "| Locale | In sync | Stale | Missing | Unindexed | Human-edited | Orphaned |",
    "| :--- | ---: | ---: | ---: | ---: | ---: | ---: |",
  ];

  for (const loc of report.locales) {
    if (loc.malformedState) {
      lines.push(`| \`${loc.locale}\` | — | — | — | — | — | Malformed state |`);
      continue;
    }
    lines.push(
      `| \`${loc.locale}\` | ${loc.inSync.length} | ${loc.stale.length} | ${loc.missing.length} | ${loc.missingState.length} | ${loc.humanEdited.length} | ${loc.orphaned.length} |`,
    );
  }

  if (!report.hasIssues) {
    lines.push("", "All locales are synchronized with canonical English sources.");
    return `${lines.join("\n")}\n`;
  }

  lines.push("", "### Files requiring attention", "");
  for (const loc of report.locales) {
    if (loc.malformedState) {
      lines.push(`- **\`${loc.locale}\`**: ${loc.malformedState}`);
      continue;
    }
    for (const item of loc.stale) {
      const commitHint = item.source_commit ? ` (baseline \`${item.source_commit.slice(0, 7)}\`)` : " (no git baseline)";
      lines.push(`- **\`${loc.locale}\` stale**: \`${item.source}\` → \`${item.localized}\`${commitHint}`);
    }
    for (const item of loc.missing) {
      lines.push(`- **\`${loc.locale}\` missing**: \`${item.source}\` → \`${item.localized}\``);
    }
    for (const item of loc.missingState) {
      lines.push(`- **\`${loc.locale}\` unindexed**: \`${item.source}\` → \`${item.localized}\``);
    }
    for (const item of loc.humanEdited) {
      lines.push(`- **\`${loc.locale}\` human-edited**: \`${item.localized}\` differs from recorded baseline`);
    }
    for (const item of loc.orphaned) {
      lines.push(`- **\`${loc.locale}\` orphaned**: \`${item.localized}\` (${item.reason})`);
    }
  }

  return `${lines.join("\n")}\n`;
}

function parseArgs(argv) {
  const opts = {
    locales: /** @type {string[]} */ ([]),
    json: false,
    markdown: false,
    strict: false,
    writeState: false,
    prune: false,
  };
  for (let i = 0; i < argv.length; i += 1) {
    const arg = argv[i];
    if (arg === "--json") opts.json = true;
    else if (arg === "--markdown") opts.markdown = true;
    else if (arg === "--strict") opts.strict = true;
    else if (arg === "--write-state") opts.writeState = true;
    else if (arg === "--prune") opts.prune = true;
    else if (arg === "--locale" && i + 1 < argv.length) {
      i += 1;
      opts.locales.push(...argv[i].split(",").map((s) => s.trim()).filter(Boolean));
    } else {
      throw new Error(`Unknown argument: ${arg}`);
    }
  }
  return opts;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const repoRoot = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
  const opts = parseArgs(process.argv.slice(2));

  if (opts.writeState) {
    writeLocaleStates(repoRoot, { locales: opts.locales, prune: opts.prune })
      .then((written) => {
        for (const item of written) {
          console.log(
            `Updated ${item.stateFile}: ${item.recorded} file(s) recorded, ${item.skippedMissing} missing skipped.`,
          );
        }
      })
      .catch((error) => {
        console.error(error instanceof Error ? error.message : String(error));
        process.exitCode = 1;
      });
  } else {
    checkLocalizationSync(repoRoot, { locales: opts.locales })
      .then((report) => {
        if (opts.json) {
          console.log(JSON.stringify(report, null, 2));
        } else if (opts.markdown) {
          process.stdout.write(formatMarkdownSummary(report));
        } else {
          for (const loc of report.locales) {
            if (loc.malformedState) {
              console.log(`${loc.locale}: MALFORMED (${loc.malformedState})`);
              continue;
            }
            console.log(
              `${loc.locale}: ${loc.inSync.length} in-sync, ${loc.stale.length} stale, ${loc.missing.length} missing, ${loc.missingState.length} unindexed, ${loc.humanEdited.length} human-edited, ${loc.orphaned.length} orphaned`,
            );
          }
        }
        if (opts.strict && report.hasIssues) {
          process.exitCode = 1;
        }
      })
      .catch((error) => {
        console.error(error instanceof Error ? error.message : String(error));
        process.exitCode = 1;
      });
  }
}
