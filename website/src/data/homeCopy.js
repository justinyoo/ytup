// @ts-check

/**
 * Localized landing-page copy consumed by `src/components/HomePage.astro`.
 * Inline backtick spans (e.g. `` `--dry-run` ``) are parsed safely into `<code>` elements
 * without raw HTML injection or SmartyPants en-dash mangling.
 *
 * @typedef {{
 *   ariaIntro: string;
 *   eyebrow: string;
 *   heroTitle: string;
 *   heroLead: string;
 *   primaryCta: string;
 *   secondaryCta: string;
 *   installNotes: {
 *     npm: string;
 *     dotnet: string;
 *     npx: string;
 *     dnx: string;
 *   };
 *   ariaCapabilities: string;
 *   capabilitiesKicker: string;
 *   features: Array<{ num: string; title: string; body: string }>;
 *   ariaSections: string;
 *   sectionsKicker: string;
 *   routes: Array<{ slug: string; label: string; title: string; body: string }>;
 * }} HomeCopy
 */

/** @type {Record<string, HomeCopy>} */
export const HOME_COPY = {
  root: {
    ariaIntro: 'Introduction',
    eyebrow: 'CLI for YouTube Publishing',
    heroTitle: 'Upload, update, and publish YouTube videos from your terminal.',
    heroLead:
      'Validate against YouTube limits first, upload privately with automatic resume, and manage thumbnails, captions, playlists, and multilingual localizations. Automate safely with `--dry-run` and `--json`.',
    primaryCta: 'Get Started →',
    secondaryCta: 'Commands & Options',
    installNotes: {
      npm: 'Node.js 22+ · Installs only the self-contained native binary for your OS/CPU via `@ytup/*`. No .NET runtime required.',
      dotnet:
        '.NET 10 SDK+ · Self-contained RID packages for Windows, macOS, and Linux (`x64`/`arm64`).',
      npx: "Run on demand without installing globally. Always use scoped `@ytup/cli` (`-y` skips npm's install prompt).",
      dnx: 'Run directly from nuget.org (.NET 10 SDK+). Keep `--` before `ytup` commands and flags.',
    },
    ariaCapabilities: 'Core capabilities',
    capabilitiesKicker: 'Core Capabilities',
    features: [
      {
        num: '01',
        title: 'Private-first & Auto-resume',
        body: 'Uploads every video as private first, applies thumbnail, captions, and playlist, then publishes or schedules. Re-running resumes seamlessly if any step fails.',
      },
      {
        num: '02',
        title: 'Update with Before/After Diff',
        body: 'Edits uploaded videos via `ytup update` and previews metadata, localization, caption, playlist, and schedule diffs with `--dry-run`.',
      },
      {
        num: '03',
        title: 'Least-privilege OAuth & PKCE',
        body: 'Uses a Desktop app OAuth client with PKCE (S256), loopback `state` validation, DPAPI/`0600` storage, and optional `--upload-only` scope.',
      },
      {
        num: '04',
        title: 'Multi-account Profiles & Defaults',
        body: 'Separates Google accounts and YouTube channels into named profiles with isolated progress and reusable per-profile `ytup defaults`.',
      },
      {
        num: '05',
        title: 'Multilingual Localizations',
        body: 'Authors, merges, updates, and removes localized titles and `descriptionFile` entries with VS Code JSON Schema completion.',
      },
      {
        num: '06',
        title: 'AI Agent Skills & /llms.txt',
        body: 'Ships four safety-gated Agent Skills (Copilot CLI, Claude Code, Codex, Cursor, Gemini) plus machine-readable `--json` and hosted `/llms.txt`.',
      },
    ],
    ariaSections: 'Documentation sections',
    sectionsKicker: 'Explore the Docs (Diátaxis)',
    routes: [
      {
        slug: 'getting-started/quickstart',
        label: 'Getting Started',
        title: 'Quickstart & OAuth Setup',
        body: 'Preview locally with `--dry-run`, install via npm or .NET, and configure Google Cloud Desktop OAuth once.',
      },
      {
        slug: 'guides/uploading',
        label: 'Guides',
        title: 'Upload, Update & Automate',
        body: 'Task-oriented workflows for profiles, multilingual localizations, CI scripts, and AI coding agents.',
      },
      {
        slug: 'reference/commands',
        label: 'Reference',
        title: 'Commands, Schema & Quota',
        body: 'Full CLI flags, JSON metadata precedence, YouTube API validation rules, and daily quota costs.',
      },
      {
        slug: 'architecture/overview',
        label: 'Architecture',
        title: 'Security & Supply Chain',
        body: 'Resumable upload pipeline, OAuth PKCE/DPAPI security model, RID/npm packaging, and Trusted Publishing.',
      },
    ],
  },
};

/**
 * Returns the localized home copy for a locale key, falling back to English (`root`).
 *
 * @param {string} locale
 * @returns {HomeCopy}
 */
export function getHomeCopy(locale) {
  return HOME_COPY[locale] ?? HOME_COPY.root;
}
