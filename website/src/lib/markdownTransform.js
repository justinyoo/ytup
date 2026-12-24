// @ts-check
import path from 'node:path';
import {
  REPO_GITHUB_URL,
  SITE_BASE,
  getUiStringsForLang,
  isKnownSubLocale,
} from '../config/locales.js';

/**
 * Strips inline Markdown formatting to produce clean plain text for title / description metadata.
 *
 * @param {string} text
 * @returns {string}
 */
export function stripInlineMarkdown(text) {
  let plain = text
    .replace(/!\[([^\]]*)\]\([^)]+\)/g, '$1')
    .replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')
    .replace(/`([^`]+)`/g, '$1')
    .replace(/(\*\*|__)(.*?)\1/g, '$2')
    .replace(/(\*|_)(.*?)\1/g, '$2');

  let previous;
  do {
    previous = plain;
    plain = plain.replace(/<[^<>]+>/g, '');
  } while (plain !== previous);

  return plain.replace(/[<>]/g, '').replace(/\s+/g, ' ').trim();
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

/**
 * Maps English and localized bold callout labels (plus GitHub alert keywords) to Starlight aside kinds.
 * Covers all 6 supported site languages: EN, KO, JA, ZH-CN, ES-ES, PT-BR.
 *
 * @type {Record<string, 'note' | 'tip' | 'caution'>}
 */
const CALLOUT_MAP = {
  // English & GitHub Alert keywords
  note: 'note',
  important: 'note',
  tip: 'tip',
  warning: 'caution',
  caution: 'caution',
  // Korean (ko-kr)
  참고: 'note',
  '참고 사항': 'note',
  중요: 'note',
  팁: 'tip',
  경고: 'caution',
  주의: 'caution',
  // Japanese (ja-jp)
  注: 'note',
  メモ: 'note',
  補足: 'note',
  重要: 'note',
  ヒント: 'tip',
  注意: 'caution',
  警告: 'caution',
  // Simplified Chinese (zh-cn)
  说明: 'note',
  备注: 'note',
  注记: 'note',
  提示: 'tip',
  // Spanish (es-es)
  nota: 'note',
  importante: 'note',
  consejo: 'tip',
  advertencia: 'caution',
  precaución: 'caution',
  cuidado: 'caution',
  // Brazilian Portuguese (pt-br)
  observação: 'note',
  dica: 'tip',
  aviso: 'caution',
  atenção: 'caution',
};

const CALLOUT_LABELS_PATTERN = Object.keys(CALLOUT_MAP)
  .sort((a, b) => b.length - a.length)
  .map((label) => label.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'))
  .join('|');

const BOLD_CALLOUT_REGEX = new RegExp(
  `^>\\s*\\*\\*(${CALLOUT_LABELS_PATTERN})[:：]?\\*\\*[:：]?\\s*(.*)$`,
  'i',
);

const GITHUB_ALERT_REGEX = /^>\s*\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*(.*)$/i;

/**
 * Builds a Starlight `:::caution` Markdown aside informing readers that a localized document
 * lags behind its canonical English source.
 *
 * @param {string | undefined} lang
 * @param {string} englishRouteUrl
 * @returns {string}
 */
export function buildOutdatedBannerMarkdown(lang, englishRouteUrl) {
  const ui = getUiStringsForLang(lang);
  return `:::caution[${ui.outdatedTitle}]\n${ui.outdatedBody(englishRouteUrl)}\n:::`;
}

/**
 * Converts portable Markdown callout blockquotes (`> **Note:** ...`, localized equivalents, or
 * GitHub alert syntax `> [!NOTE]`) into Starlight aside directives (`:::note ... :::`) and
 * rewrites relative links outside fenced code blocks.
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

    const githubAlertMatch = line.match(GITHUB_ALERT_REGEX);
    const boldCalloutMatch = githubAlertMatch ? null : line.match(BOLD_CALLOUT_REGEX);
    const calloutMatch = githubAlertMatch || boldCalloutMatch;
    if (calloutMatch) {
      const kind = calloutMatch[1].toLowerCase();
      const starlightKind = CALLOUT_MAP[kind] ?? 'note';
      /** @type {string[]} */
      const asideLines = [];
      const firstLine = calloutMatch[2].trim();
      if (firstLine) {
        asideLines.push(rewriteLinksInLine(firstLine, repoRelFilePath, options));
      }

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
 * Converts a Bash/zsh multi-line shell snippet using trailing `\` line continuations
 * into an equivalent PowerShell snippet using trailing backticks (`` ` ``).
 *
 * @param {string} code
 * @returns {string}
 */
export function bashToPowerShell(code) {
  return code
    .split('\n')
    .map((line) => {
      if (/^\s*#/.test(line)) return line;
      return line.replace(/(\s)\\\s*$/, '$1`');
    })
    .join('\n');
}

/**
 * Checks whether a shell code body uses trailing `\` line continuations outside `#` comments.
 *
 * @param {string} code
 * @returns {boolean}
 */
function hasBashLineContinuation(code) {
  return code.split('\n').some((line) => !/^\s*#/.test(line) && /\s\\\s*$/.test(line));
}

/**
 * Strips common leading indentation from a block of lines so nested list code blocks render cleanly.
 *
 * @param {string[]} blockLines
 * @param {string} indent
 * @returns {string}
 */
function dedentLines(blockLines, indent) {
  if (!indent) return blockLines.join('\n');
  return blockLines
    .map((line) => (line.startsWith(indent) ? line.slice(indent.length) : line))
    .join('\n');
}

/**
 * Escapes HTML special characters for safe attribute/text interpolation.
 *
 * @param {string} value
 * @returns {string}
 */
function escapeHtml(value) {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

/**
 * Extracts portable tab groups from transformed Markdown so the loader can render each panel
 * through Astro's Markdown/Expressive Code pipeline and splice native `<starlight-tabs>` HTML:
 *
 * 1. Explicit portable comment groups:
 *    `<!-- tabs:install -->` / `<!-- tab:npm -->` ... `<!-- tab:.NET -->` ... `<!-- /tabs -->`
 * 2. Adjacent `bash`/`sh`/`zsh` + `powershell`/`pwsh` fenced blocks -> synced `shell` tabs
 * 3. Standalone multi-line `bash`/`sh`/`zsh` blocks using `\` line continuations ->
 *    synced `shell` tabs (`Bash / zsh` + auto-generated `PowerShell` using backticks)
 *
 * @param {string} markdown
 * @returns {{
 *   markdown: string;
 *   groups: Array<{ placeholder: string; syncKey: string; tabs: Array<{ label: string; markdown: string }> }>;
 * }}
 */
export function extractTabGroups(markdown) {
  const lines = markdown.split('\n');
  /** @type {string[]} */
  const out = [];
  /** @type {Array<{ placeholder: string; syncKey: string; tabs: Array<{ label: string; markdown: string }> }>} */
  const groups = [];

  /**
   * Attempts to read a fenced code block starting at `startIndex`.
   * @param {number} startIndex
   */
  function readFencedBlock(startIndex) {
    const startLine = lines[startIndex];
    const open = startLine.match(/^(\s*)(`{3,}|~{3,})(\S*).*$/);
    if (!open) return null;

    const indent = open[1];
    const fence = open[2];
    const fenceChar = fence[0];
    const lang = open[3].toLowerCase();

    let endIndex = startIndex + 1;
    while (endIndex < lines.length) {
      const closeMatch = lines[endIndex].match(/^(\s*)(`{3,}|~{3,})\s*$/);
      if (closeMatch && closeMatch[2][0] === fenceChar && closeMatch[2].length >= fence.length) {
        break;
      }
      endIndex++;
    }
    if (endIndex >= lines.length) return null;

    const rawBlockLines = lines.slice(startIndex, endIndex + 1);
    const codeLines = lines.slice(startIndex + 1, endIndex);

    return {
      indent,
      lang,
      endIndex,
      markdown: dedentLines(rawBlockLines, indent),
      code: dedentLines(codeLines, indent),
    };
  }

  for (let i = 0; i < lines.length; i++) {
    const line = lines[i];

    // 1. Explicit portable comment tab group: <!-- tabs:<syncKey> --> ... <!-- /tabs -->
    const explicitStart = line.match(/^(\s*)<!--\s*tabs:([A-Za-z0-9_-]+)\s*-->\s*$/);
    if (explicitStart) {
      const indent = explicitStart[1];
      const syncKey = explicitStart[2];
      let endIndex = i + 1;
      while (endIndex < lines.length && !/^\s*<!--\s*\/tabs\s*-->\s*$/.test(lines[endIndex])) {
        endIndex++;
      }

      if (endIndex < lines.length) {
        /** @type {Array<{ label: string; lines: string[] }>} */
        const rawTabs = [];
        /** @type {{ label: string; lines: string[] } | null} */
        let currentTab = null;

        for (let j = i + 1; j < endIndex; j++) {
          const tabMarker = lines[j].match(/^\s*<!--\s*tab:(.+?)\s*-->\s*$/);
          if (tabMarker) {
            currentTab = { label: tabMarker[1].trim(), lines: [] };
            rawTabs.push(currentTab);
          } else if (currentTab) {
            currentTab.lines.push(lines[j]);
          }
        }

        if (rawTabs.length >= 2) {
          const placeholder = `<div data-ytup-tab-group="${groups.length}"></div>`;
          groups.push({
            placeholder,
            syncKey,
            tabs: rawTabs.map((tab) => ({
              label: tab.label,
              markdown: dedentLines(tab.lines, indent).trim(),
            })),
          });
          out.push(`${indent}${placeholder}`);
          i = endIndex;
          continue;
        }
      }
    }

    // 2 & 3. Shell fenced code blocks (explicit bash+powershell pair or multiline bash `\`)
    const block = readFencedBlock(i);
    if (block && ['bash', 'sh', 'zsh'].includes(block.lang)) {
      // Peek past blank lines for an immediately following PowerShell block at the same indent
      let nextIdx = block.endIndex + 1;
      while (nextIdx < lines.length && lines[nextIdx].trim() === '') {
        nextIdx++;
      }
      const nextBlock = nextIdx < lines.length ? readFencedBlock(nextIdx) : null;

      if (
        nextBlock &&
        nextBlock.indent === block.indent &&
        ['powershell', 'pwsh'].includes(nextBlock.lang)
      ) {
        const placeholder = `<div data-ytup-tab-group="${groups.length}"></div>`;
        groups.push({
          placeholder,
          syncKey: 'shell',
          tabs: [
            { label: 'Bash / zsh', markdown: block.markdown },
            { label: 'PowerShell', markdown: nextBlock.markdown },
          ],
        });
        out.push(`${block.indent}${placeholder}`);
        i = nextBlock.endIndex;
        continue;
      }

      if (hasBashLineContinuation(block.code)) {
        const psCode = bashToPowerShell(block.code);
        const psMarkdown = `\`\`\`powershell\n${psCode}\n\`\`\``;
        const placeholder = `<div data-ytup-tab-group="${groups.length}"></div>`;
        groups.push({
          placeholder,
          syncKey: 'shell',
          tabs: [
            { label: 'Bash / zsh', markdown: block.markdown },
            { label: 'PowerShell', markdown: psMarkdown },
          ],
        });
        out.push(`${block.indent}${placeholder}`);
        i = block.endIndex;
        continue;
      }

      // Unpaired single-line bash block: pass through verbatim
      for (let k = i; k <= block.endIndex; k++) {
        out.push(lines[k]);
      }
      i = block.endIndex;
      continue;
    }

    // Any other fenced block (json, mermaid, text, etc.): pass through verbatim
    if (block) {
      for (let k = i; k <= block.endIndex; k++) {
        out.push(lines[k]);
      }
      i = block.endIndex;
      continue;
    }

    out.push(line);
  }

  return {
    markdown: out.join('\n'),
    groups,
  };
}

/**
 * Renders Starlight's native `<starlight-tabs>` HTML markup from pre-rendered tab panel HTML strings.
 * Matches `@astrojs/starlight`'s `Tabs.astro` structure so CSS, keyboard navigation, and synced
 * `localStorage` persistence work identically across MDX and portable Markdown pages.
 *
 * @param {{ syncKey: string; tabs: Array<{ label: string }> }} group
 * @param {string[]} renderedPanels
 * @param {number} groupIndex
 * @param {string} idPrefix
 * @returns {string}
 */
export function renderStarlightTabsHtml(group, renderedPanels, groupIndex, idPrefix) {
  const safePrefix = idPrefix.replace(/[^a-zA-Z0-9_-]/g, '-');
  const tabItems = group.tabs
    .map((tab, idx) => {
      const tabId = `ytup-tab-${safePrefix}-${groupIndex}-${idx}`;
      const panelId = `ytup-panel-${safePrefix}-${groupIndex}-${idx}`;
      const selected = idx === 0 ? 'true' : 'false';
      const tabIndex = idx === 0 ? '0' : '-1';
      return `<li role="presentation" class="tab"><a role="tab" href="#${panelId}" id="${tabId}" aria-selected="${selected}" tabindex="${tabIndex}">${escapeHtml(tab.label)}</a></li>`;
    })
    .join('');

  const panelItems = renderedPanels
    .map((panelHtml, idx) => {
      const tabId = `ytup-tab-${safePrefix}-${groupIndex}-${idx}`;
      const panelId = `ytup-panel-${safePrefix}-${groupIndex}-${idx}`;
      const hiddenAttr = idx === 0 ? '' : ' hidden';
      return `<div id="${panelId}" role="tabpanel" aria-labelledby="${tabId}"${hiddenAttr}>${panelHtml}</div>`;
    })
    .join('');

  return `<ytup-tabs data-sync-key="${escapeHtml(group.syncKey)}"><div class="tablist-wrapper not-content"><ul role="tablist">${tabItems}</ul></div>${panelItems}<ytup-tabs-restore></ytup-tabs-restore></ytup-tabs>`;
}

/**
 * Extracts ```` ```mermaid ```` fenced blocks so the site renders interactive SVG diagrams
 * (while keeping `docs/` pure portable Markdown and preserving Mermaid source in `<pre>` for
 * `llms-full.txt` and no-JS environments).
 *
 * @param {string} markdown
 * @returns {{
 *   markdown: string;
 *   diagrams: Array<{ placeholder: string; code: string }>;
 * }}
 */
export function extractMermaidDiagrams(markdown) {
  const lines = markdown.split('\n');
  /** @type {string[]} */
  const out = [];
  /** @type {Array<{ placeholder: string; code: string }>} */
  const diagrams = [];

  for (let i = 0; i < lines.length; i++) {
    const open = lines[i].match(/^(\s*)(`{3,}|~{3,})(\S*).*$/);
    if (!open) {
      out.push(lines[i]);
      continue;
    }

    const indent = open[1];
    const fence = open[2];
    const fenceChar = fence[0];
    const lang = open[3].toLowerCase();

    let endIndex = i + 1;
    while (endIndex < lines.length) {
      const closeMatch = lines[endIndex].match(/^(\s*)(`{3,}|~{3,})\s*$/);
      if (closeMatch && closeMatch[2][0] === fenceChar && closeMatch[2].length >= fence.length) {
        break;
      }
      endIndex++;
    }

    if (endIndex >= lines.length) {
      out.push(lines[i]);
      continue;
    }

    if (lang === 'mermaid') {
      const code = dedentLines(lines.slice(i + 1, endIndex), indent).trim();
      const placeholder = `<div data-ytup-mermaid="${diagrams.length}"></div>`;
      diagrams.push({ placeholder, code });
      out.push(`${indent}${placeholder}`);
      i = endIndex;
      continue;
    }

    for (let k = i; k <= endIndex; k++) {
      out.push(lines[k]);
    }
    i = endIndex;
  }

  return {
    markdown: out.join('\n'),
    diagrams,
  };
}

/**
 * Renders the container HTML for a Mermaid diagram block.
 *
 * @param {string} diagramCode
 * @param {number} index
 * @param {string} idPrefix
 * @returns {string}
 */
export function renderMermaidBlockHtml(diagramCode, index, idPrefix) {
  const safePrefix = idPrefix.replace(/[^a-zA-Z0-9_-]/g, '-');
  const diagramId = `ytup-mermaid-${safePrefix}-${index}`;
  return `<figure class="ytup-mermaid-frame not-content"><div class="ytup-mermaid" data-mermaid-id="${diagramId}"><pre class="ytup-mermaid__source">${escapeHtml(diagramCode)}</pre></div></figure>`;
}

/**
 * Wraps rendered `<table>` elements in a scroll container so tables can use native `display: table; width: 100%`
 * (keeping thead/tbody flush to the full container width) while still scrolling horizontally on narrow screens.
 *
 * @param {string} html
 * @returns {string}
 */
export function wrapTablesHtml(html) {
  return html.replace(/<table\b[\s\S]*?<\/table>/g, (tableHtml) => `<div class="ytup-table-scroll">${tableHtml}</div>`);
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
