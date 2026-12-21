// @ts-check
import path from 'node:path';
import { REPO_GITHUB_URL, SITE_BASE, isKnownSubLocale } from '../config/locales.js';

/**
 * Strips inline Markdown formatting to produce clean plain text for title / description metadata.
 *
 * @param {string} text
 * @returns {string}
 */
export function stripInlineMarkdown(text) {
  return text
    .replace(/!\[([^\]]*)\]\([^)]+\)/g, '$1')
    .replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')
    .replace(/`([^`]+)`/g, '$1')
    .replace(/(\*\*|__)(.*?)\1/g, '$2')
    .replace(/(\*|_)(.*?)\1/g, '$2')
    .replace(/<[^>]+>/g, '')
    .replace(/\s+/g, ' ')
    .trim();
}

/**
 * Parses optional simple YAML frontmatter (`key: value`) from the top of a Markdown file.
 * Portable docs under `docs/` normally omit frontmatter, while localized or future docs may include it.
 *
 * @param {string} raw
 * @returns {{ frontmatter: Record<string, string>; content: string }}
 */
export function extractFrontmatter(raw) {
  const normalized = raw.replace(/\r\n/g, '\n');
  const match = normalized.match(/^---\n([\s\S]*?)\n---\n?/);
  if (!match) {
    return { frontmatter: {}, content: normalized };
  }

  /** @type {Record<string, string>} */
  const frontmatter = {};
  for (const line of match[1].split('\n')) {
    const kv = line.match(/^([A-Za-z0-9_-]+)\s*:\s*(.+?)\s*$/);
    if (!kv) continue;
    const key = kv[1];
    let value = kv[2];
    if (
      (value.startsWith('"') && value.endsWith('"')) ||
      (value.startsWith("'") && value.endsWith("'"))
    ) {
      value = value.slice(1, -1);
    }
    frontmatter[key] = value;
  }

  return {
    frontmatter,
    content: normalized.slice(match[0].length),
  };
}

/**
 * Extracts the first `# H1` heading and removes it from the Markdown body so Starlight renders
 * a single `<h1>` via PageTitle. Also extracts the first prose paragraph as a fallback description.
 *
 * @param {string} markdown
 * @returns {{ title: string | undefined; description: string | undefined; body: string }}
 */
export function extractTitleAndDescription(markdown) {
  const lines = markdown.split('\n');
  let inFence = false;
  let fenceChar = '';
  let title;
  let titleLineIndex = -1;

  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    const fenceMatch = line.match(/^(\s*)(`{3,}|~{3,})/);
    if (fenceMatch) {
      const char = fenceMatch[2][0];
      if (!inFence) {
        inFence = true;
        fenceChar = char;
      } else if (char === fenceChar) {
        inFence = false;
        fenceChar = '';
      }
      continue;
    }

    if (!inFence) {
      const h1 = line.match(/^#\s+(.+?)\s*$/);
      if (h1) {
        title = stripInlineMarkdown(h1[1]);
        titleLineIndex = i;
        break;
      }
    }
  }

  let bodyLines = lines;
  if (titleLineIndex >= 0) {
    const nextBlank = lines[titleLineIndex + 1]?.trim() === '' ? 1 : 0;
    bodyLines = [
      ...lines.slice(0, titleLineIndex),
      ...lines.slice(titleLineIndex + 1 + nextBlank),
    ];
  }

  // Find the first prose paragraph for meta description / llms.txt summary.
  /** @type {string[]} */
  const paraLines = [];
  inFence = false;
  fenceChar = '';
  for (const line of bodyLines) {
    const fenceMatch = line.match(/^(\s*)(`{3,}|~{3,})/);
    if (fenceMatch) {
      const char = fenceMatch[2][0];
      if (!inFence) {
        inFence = true;
        fenceChar = char;
      } else if (char === fenceChar) {
        inFence = false;
        fenceChar = '';
      }
      if (paraLines.length > 0) break;
      continue;
    }
    if (inFence) continue;

    const trimmed = line.trim();
    if (trimmed === '') {
      if (paraLines.length > 0) break;
      continue;
    }
    if (
      paraLines.length === 0 &&
      (trimmed.startsWith('#') ||
        trimmed.startsWith('>') ||
        trimmed.startsWith('|') ||
        trimmed.startsWith('- ') ||
        trimmed.startsWith('* ') ||
        /^\d+\.\s/.test(trimmed))
    ) {
      continue;
    }
    paraLines.push(trimmed);
  }

  const description = paraLines.length > 0 ? stripInlineMarkdown(paraLines.join(' ')) : undefined;

  return {
    title,
    description,
    body: bodyLines.join('\n'),
  };
}

/**
 * Rewrites a single Markdown link target relative to a repository-relative file path (e.g.
 * `docs/getting-started/quickstart.md` or `docs/ko/getting-started/quickstart.md`).
 *
 * - Links inside `docs/` become Starlight routes prefixed with `base` (locale-aware).
 * - Links outside `docs/` become canonical GitHub blob/tree URLs.
 * - External URLs and same-page `#fragment` links are returned unchanged.
 *
 * @param {string} target
 * @param {string} repoRelFilePath POSIX path relative to repo root (e.g. `docs/getting-started/quickstart.md`)
 * @param {{ base?: string; repoUrl?: string }} [options]
 * @returns {string}
 */
export function rewriteLinkTarget(target, repoRelFilePath, options = {}) {
  const trimmed = target.trim();
  if (
    !trimmed ||
    trimmed.startsWith('#') ||
    trimmed.startsWith('https://') ||
    trimmed.startsWith('http://') ||
    trimmed.startsWith('mailto:')
  ) {
    return target;
  }

  const base = (options.base ?? SITE_BASE).replace(/\/+$/, '');
  const repoUrl = (options.repoUrl ?? REPO_GITHUB_URL).replace(/\/+$/, '');

  const hashIdx = trimmed.indexOf('#');
  const rawPath = hashIdx >= 0 ? trimmed.slice(0, hashIdx) : trimmed;
  const fragment = hashIdx >= 0 ? trimmed.slice(hashIdx) : '';

  if (!rawPath) {
    return target;
  }

  const isDirectoryTarget = rawPath.endsWith('/');
  const sourceDir = path.posix.dirname(repoRelFilePath.replace(/\\/g, '/'));
  const resolved = path.posix.normalize(path.posix.join(sourceDir, rawPath));

  // Stay inside docs/ -> route to Starlight page
  if (resolved.startsWith('docs/')) {
    const insideDocs = resolved.slice('docs/'.length);

    if (insideDocs === 'README.md') {
      return `${base}/${fragment}`;
    }

    const parts = insideDocs.split('/');
    if (parts.length === 2 && isKnownSubLocale(parts[0]) && parts[1] === 'README.md') {
      return `${base}/${parts[0]}/${fragment}`;
    }

    if (insideDocs.endsWith('.md')) {
      const slug = insideDocs.slice(0, -'.md'.length);
      return `${base}/${slug}/${fragment}`;
    }
  }

  // Outside docs/ (or non-markdown files) -> canonical GitHub URL
  const cleanedRepoPath = resolved.replace(/^\.\//, '').replace(/\/+$/, '');
  if (isDirectoryTarget) {
    return `${repoUrl}/tree/main/${cleanedRepoPath}/${fragment}`;
  }
  return `${repoUrl}/blob/main/${cleanedRepoPath}${fragment}`;
}

/**
 * Rewrites Markdown links on a single line while preserving inline code spans (`` `...` ``).
 *
 * @param {string} line
 * @param {string} repoRelFilePath
 * @param {{ base?: string; repoUrl?: string }} [options]
 * @returns {string}
 */
function rewriteLinksInLine(line, repoRelFilePath, options) {
  // Single left-to-right pass: skip standalone inline code spans (`...`), while still rewriting
  // Markdown links whose label contains inline code (e.g. [`InputFileGuard`](../architecture/security.md)).
  return line.replace(
    /(`+[^`]*`+)|(!?\[(?:[^\]\\`]|\\.|`[^`]*`)*\]\()([^)\s]+)((?:\s+"[^"]*")?\))/g,
    (_full, codeSpan, prefix, target, suffix) => {
      if (codeSpan) return codeSpan;
      const rewritten = rewriteLinkTarget(target, repoRelFilePath, options);
      return `${prefix}${rewritten}${suffix}`;
    },
  );
}

const CALLOUT_MAP = {
  note: 'note',
  important: 'note',
  tip: 'tip',
  warning: 'caution',
  caution: 'caution',
};

/**
 * Converts portable Markdown callout blockquotes (`> **Note:** ...`) into Starlight aside directives
 * (`:::note ... :::`) and rewrites relative links outside fenced code blocks.
 *
 * @param {string} body
 * @param {string} repoRelFilePath
 * @param {{ base?: string; repoUrl?: string }} [options]
 * @returns {string}
 */
export function rewriteBodyLinksAndCallouts(body, repoRelFilePath, options = {}) {
  const lines = body.split('\n');
  /** @type {string[]} */
  const out = [];
  let inFence = false;
  let fenceChar = '';

  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];
    const fenceMatch = line.match(/^(\s*)(`{3,}|~{3,})/);
    if (fenceMatch) {
      const char = fenceMatch[2][0];
      if (!inFence) {
        inFence = true;
        fenceChar = char;
      } else if (char === fenceChar) {
        inFence = false;
        fenceChar = '';
      }
      out.push(line);
      continue;
    }

    if (inFence) {
      out.push(line);
      continue;
    }

    const calloutMatch = line.match(
      /^>\s*\*\*(Note|Tip|Warning|Caution|Important):?\*\*:?\s*(.*)$/i,
    );
    if (calloutMatch) {
      const kind = /** @type {keyof typeof CALLOUT_MAP} */ (calloutMatch[1].toLowerCase());
      const starlightKind = CALLOUT_MAP[kind] ?? 'note';
      /** @type {string[]} */
      const asideLines = [rewriteLinksInLine(calloutMatch[2], repoRelFilePath, options)];

      while (i + 1 < lines.length && /^>/.test(lines[i + 1])) {
        i++;
        const stripped = lines[i].replace(/^>\s?/, '');
        asideLines.push(rewriteLinksInLine(stripped, repoRelFilePath, options));
      }

      out.push(`:::${starlightKind}`);
      out.push(...asideLines);
      out.push(':::');
      continue;
    }

    out.push(rewriteLinksInLine(line, repoRelFilePath, options));
  }

  return out.join('\n');
}

/**
 * Full transformation pipeline for a portable Markdown document under `docs/`.
 *
 * @param {string} rawMarkdown
 * @param {string} repoRelFilePath POSIX path relative to repo root (e.g. `docs/getting-started/quickstart.md`)
 * @param {{ base?: string; repoUrl?: string }} [options]
 * @returns {{ title: string; description: string; body: string; frontmatter: Record<string, string> }}
 */
export function transformPortableDoc(rawMarkdown, repoRelFilePath, options = {}) {
  const { frontmatter, content } = extractFrontmatter(rawMarkdown);
  const { title: extractedTitle, description: extractedDescription, body: bodyWithoutH1 } =
    extractTitleAndDescription(content);

  const transformedBody = rewriteBodyLinksAndCallouts(bodyWithoutH1, repoRelFilePath, options);
  const fallbackTitle = path.posix.basename(repoRelFilePath, '.md');

  return {
    title: frontmatter.title || extractedTitle || fallbackTitle,
    description: frontmatter.description || extractedDescription || '',
    body: transformedBody,
    frontmatter,
  };
}
