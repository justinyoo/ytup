import { readdir, readFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { docsLoader } from '@astrojs/starlight/loaders';
import type { Loader, LoaderContext } from 'astro/loaders';
import {
  REPO_GITHUB_URL,
  SITE_BASE,
  isEnabledSubLocale,
  isKnownSubLocale,
} from '../config/locales.js';
import {
  extractMermaidDiagrams,
  extractTabGroups,
  renderMermaidBlockHtml,
  renderStarlightTabsHtml,
  transformPortableDoc,
  wrapTablesHtml,
} from '../lib/markdownTransform.js';

/**
 * Recursively collects all `.md` files under `dir`, returning paths relative to `rootDir` in POSIX form.
 */
async function collectMarkdownFiles(dir: string, rootDir: string): Promise<string[]> {
  const entries = await readdir(dir, { withFileTypes: true });
  const results: string[] = [];

  for (const entry of entries) {
    if (entry.name.startsWith('.') || entry.name.startsWith('_')) {
      continue;
    }
    const fullPath = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      results.push(...(await collectMarkdownFiles(fullPath, rootDir)));
    } else if (entry.isFile() && entry.name.endsWith('.md')) {
      const relPosix = path.relative(rootDir, fullPath).split(path.sep).join('/');
      results.push(relPosix);
    }
  }

  return results.sort();
}

/**
 * Resolves the Starlight content collection entry ID for a file relative to `docs/`,
 * or returns `null` when the file should be skipped (README hubs or disabled locale directories).
 */
function resolveEntryId(relUnderDocs: string): string | null {
  if (relUnderDocs === 'README.md') {
    return null;
  }

  const segments = relUnderDocs.split('/');
  const firstSegment = segments[0];

  if (isKnownSubLocale(firstSegment)) {
    if (!isEnabledSubLocale(firstSegment)) {
      return null;
    }
    if (segments.length === 2 && segments[1] === 'README.md') {
      return null;
    }
  }

  return relUnderDocs.slice(0, -'.md'.length);
}

/**
 * Composite Starlight docs loader:
 * 1. Runs Starlight's native `docsLoader()` for `website/src/content/docs/` (landing `index.mdx`, etc.).
 * 2. Loads portable Markdown directly from repository `../docs/` as the Single Source of Truth,
 *    routing `docs/<locale>/**` to localized Starlight routes once enabled in `src/config/locales.js`.
 */
export function ytupDocsLoader(): Loader {
  const baseLoader = docsLoader();

  async function loadExternalDocs(
    context: LoaderContext,
    websiteRoot: string,
    docsDir: string,
  ): Promise<void> {
    const files = await collectMarkdownFiles(docsDir, docsDir);

    for (const relUnderDocs of files) {
      const entryId = resolveEntryId(relUnderDocs);
      if (!entryId) {
        continue;
      }

      const fullPath = path.join(docsDir, relUnderDocs);
      const repoRelPath = `docs/${relUnderDocs}`;
      const raw = await readFile(fullPath, 'utf8');
      const { title, description, body, frontmatter } = transformPortableDoc(raw, repoRelPath, {
        base: SITE_BASE,
        repoUrl: REPO_GITHUB_URL,
      });

      const digest = context.generateDigest(`v5:${repoRelPath}:${raw}`);
      const existing = context.store.get(entryId);
      if (existing && existing.digest === digest) {
        continue;
      }

      const rawData: Record<string, unknown> = {
        ...frontmatter,
        title,
        description,
        editUrl: `${REPO_GITHUB_URL}/edit/main/${repoRelPath}`,
      };

      const data = await context.parseData({
        id: entryId,
        data: rawData,
        filePath: repoRelPath,
      });

      // Pass a virtual fileURL under website/src/content/docs/ so Starlight's built-in markdown
      // plugins (asides, heading autolinks, and locale-aware aside titles in #24) activate natively
      // without copying or duplicating any files out of docs/.
      const virtualDocUrl = pathToFileURL(
        path.resolve(websiteRoot, 'src', 'content', 'docs', relUnderDocs),
      );
      const { markdown: markdownWithTabPlaceholders, groups } = extractTabGroups(body);
      const { markdown: markdownWithPlaceholders, diagrams } = extractMermaidDiagrams(
        markdownWithTabPlaceholders,
      );
      const rendered = await context.renderMarkdown(markdownWithPlaceholders, {
        fileURL: virtualDocUrl,
      });

      if (groups.length > 0 || diagrams.length > 0) {
        let html = rendered.html;
        for (let groupIndex = 0; groupIndex < groups.length; groupIndex++) {
          const group = groups[groupIndex];
          const renderedPanels = await Promise.all(
            group.tabs.map(async (tab) => {
              const panelRendered = await context.renderMarkdown(tab.markdown, {
                fileURL: virtualDocUrl,
              });
              return panelRendered.html;
            }),
          );
          const tabsHtml = renderStarlightTabsHtml(group, renderedPanels, groupIndex, entryId);
          html = html.replace(group.placeholder, () => tabsHtml);
        }
        for (let diagramIndex = 0; diagramIndex < diagrams.length; diagramIndex++) {
          const diagram = diagrams[diagramIndex];
          const mermaidHtml = renderMermaidBlockHtml(diagram.code, diagramIndex, entryId);
          html = html.replace(diagram.placeholder, () => mermaidHtml);
        }
        rendered.html = html;
      }

      rendered.html = wrapTablesHtml(rendered.html);

      context.store.set({
        id: entryId,
        data,
        body,
        digest,
        rendered,
        filePath: repoRelPath,
      });
    }
  }

  return {
    name: 'ytup-docs-ssot-loader',
    async load(context: LoaderContext) {
      await baseLoader.load(context);

      const websiteRoot = fileURLToPath(context.config.root);
      const docsDir = path.resolve(websiteRoot, '..', 'docs');

      await loadExternalDocs(context, websiteRoot, docsDir);

      if (context.watcher) {
        context.watcher.add(docsDir);
        const onDocsChange = async (changedPath: string) => {
          const normalizedChanged = path.resolve(changedPath);
          if (normalizedChanged.startsWith(docsDir + path.sep) && normalizedChanged.endsWith('.md')) {
            context.logger.info(`Reloading portable docs from ${path.relative(docsDir, normalizedChanged)}`);
            await loadExternalDocs(context, websiteRoot, docsDir);
          }
        };
        context.watcher.on('change', onDocsChange);
        context.watcher.on('add', onDocsChange);
      }
    },
  };
}
