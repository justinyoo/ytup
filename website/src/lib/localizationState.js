// @ts-check
import { createHash } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import path from 'node:path';

/**
 * Normalizes CRLF and CR line endings to LF without trimming or altering any other characters.
 * Matches `.github/skills/localizations/SKILL.md` fingerprint rules exactly.
 *
 * @param {string} text
 * @returns {string}
 */
export function normalizeTextForHash(text) {
  return text.replace(/\r\n/g, '\n').replace(/\r/g, '\n');
}

/**
 * Computes the lowercase SHA-256 hex digest of UTF-8 text with line endings normalized to LF.
 *
 * @param {string} text
 * @returns {string}
 */
export function computeNormalizedSha256(text) {
  return createHash('sha256').update(normalizeTextForHash(text), 'utf8').digest('hex');
}

/**
 * Loads `.github/localization-state/<locale>.json`, returning `null` if absent or unreadable.
 *
 * @param {string} repoRoot
 * @param {string} locale
 * @returns {Promise<{ version: number; files: Record<string, { source_commit: string | null; source_sha256: string; localized_sha256: string }> } | null>}
 */
export async function readLocaleState(repoRoot, locale) {
  const statePath = path.join(repoRoot, '.github', 'localization-state', `${locale}.json`);
  try {
    const raw = await readFile(statePath, 'utf8');
    const parsed = JSON.parse(raw);
    if (
      parsed &&
      typeof parsed === 'object' &&
      parsed.version === 1 &&
      parsed.files &&
      typeof parsed.files === 'object'
    ) {
      return parsed;
    }
    return null;
  } catch {
    return null;
  }
}

/**
 * Determines whether a localized document is outdated compared to its canonical English source
 * by checking `.github/localization-state/<locale>.json`'s recorded `source_sha256`.
 *
 * @param {{
 *   repoRoot: string;
 *   locale: string;
 *   sourceRepoRelPath: string;
 *   stateCache?: Map<string, Awaited<ReturnType<typeof readLocaleState>>>;
 *   sourceHashCache?: Map<string, string | null>;
 * }} params
 * @returns {Promise<{ outdated: boolean; currentSourceSha256: string | null; recordedSourceSha256: string | null }>}
 */
export async function checkLocalizedDocOutdated({
  repoRoot,
  locale,
  sourceRepoRelPath,
  stateCache,
  sourceHashCache,
}) {
  let currentSourceSha256;
  if (sourceHashCache?.has(sourceRepoRelPath)) {
    currentSourceSha256 = sourceHashCache.get(sourceRepoRelPath) ?? null;
  } else {
    try {
      const sourceRaw = await readFile(path.join(repoRoot, sourceRepoRelPath), 'utf8');
      currentSourceSha256 = computeNormalizedSha256(sourceRaw);
    } catch {
      currentSourceSha256 = null;
    }
    sourceHashCache?.set(sourceRepoRelPath, currentSourceSha256);
  }

  if (!currentSourceSha256) {
    return { outdated: false, currentSourceSha256: null, recordedSourceSha256: null };
  }

  let state;
  if (stateCache?.has(locale)) {
    state = stateCache.get(locale) ?? null;
  } else {
    state = await readLocaleState(repoRoot, locale);
    stateCache?.set(locale, state);
  }

  const entry = state?.files?.[sourceRepoRelPath];
  const recordedSourceSha256 = typeof entry?.source_sha256 === 'string' ? entry.source_sha256 : null;

  return {
    outdated: recordedSourceSha256 !== currentSourceSha256,
    currentSourceSha256,
    recordedSourceSha256,
  };
}
