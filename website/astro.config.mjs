import { defineConfig } from 'astro/config';
import starlight from '@astrojs/starlight';
import starlightLlmsTxt from 'starlight-llms-txt';
import {
  ENABLED_LOCALES,
  REPO_GITHUB_URL,
  SITE_BASE,
  SITE_URL,
  buildStarlightLocales,
} from './src/config/locales.js';
import { sidebar } from './src/config/sidebar.js';
import { powershellCliGrammar } from './src/config/powershellCliGrammar.js';

const locales = buildStarlightLocales();

/**
 * Redirect each Diátaxis section root (e.g. /getting-started) to its first sidebar page
 * across all enabled locales so section URLs never return 404.
 */
const sectionRedirects = Object.fromEntries(
  ENABLED_LOCALES.flatMap((locale) => {
    const localePrefix = locale === 'root' ? '' : `/${locale}`;
    return sidebar
      .map((group) => {
        const firstSlug = group.items[0]?.slug;
        if (!firstSlug || !firstSlug.includes('/')) return null;
        const section = firstSlug.split('/')[0];
        return [`${localePrefix}/${section}`, `${SITE_BASE}${localePrefix}/${firstSlug}/`];
      })
      .filter((entry) => entry !== null);
  }),
);

export default defineConfig({
  site: SITE_URL,
  base: SITE_BASE,
  trailingSlash: 'ignore',
  redirects: sectionRedirects,
  integrations: [
    starlight({
      title: 'ytup',
      description:
        'Upload, update, and publish YouTube videos from the terminal with validation, private-first auto-resume, profiles, localizations, and AI agent skills.',
      logo: {
        src: './src/assets/icon.svg',
        alt: 'ytup',
      },
      favicon: '/favicon.svg',
      ...(locales ? { defaultLocale: 'root', locales } : {}),
      social: [
        {
          icon: 'github',
          label: 'GitHub',
          href: REPO_GITHUB_URL,
        },
      ],
      editLink: {
        baseUrl: `${REPO_GITHUB_URL}/edit/main/`,
      },
      customCss: ['./src/styles/swiss-brutalism.css'],
      components: {
        Footer: './src/components/Footer.astro',
        Head: './src/components/Head.astro',
        PageFrame: './src/components/PageFrame.astro',
        PageTitle: './src/components/PageTitle.astro',
        ThemeProvider: './src/components/LightThemeProvider.astro',
        ThemeSelect: './src/components/EmptyThemeSelect.astro',
      },
      expressiveCode: {
        themes: ['github-dark-default'],
        shiki: {
          langs: [powershellCliGrammar],
        },
        styleOverrides: {
          borderRadius: '0px',
          borderColor: '#0A0A0A',
          borderWidth: '2px',
          codeFontFamily: 'var(--sl-font-mono)',
        },
      },
      sidebar,
      plugins: [
        starlightLlmsTxt({
          projectName: 'ytup',
          description:
            'ytup is a command-line tool (distributed via npm as @ytup/cli and NuGet as ytup) for uploading, updating, and publishing YouTube videos from the terminal with pre-upload validation, private-first resumable uploads, multi-account profiles, multilingual localizations, and AI agent skills.',
          promote: ['index*', 'getting-started/**'],
          demote: ['privacy'],
          exclude: ['privacy'],
          customSelectors: {
            all: ['.ytup-cookie-settings-action', '[data-ytup-open-consent]', '.ytup-package-badges'],
          },
          customSets: [
            {
              label: 'Getting Started & Guides',
              description: 'Setup walkthroughs, OAuth configuration, and task-oriented publishing guides.',
              paths: ['getting-started/**', 'guides/**'],
            },
            {
              label: 'CLI Reference & Schema',
              description: 'Complete command options, JSON metadata schema rules, and YouTube API limits/quota.',
              paths: ['reference/**'],
            },
            {
              label: 'Architecture & Security',
              description: 'Internal pipelines, OAuth PKCE/least-privilege security design, and release supply chain.',
              paths: ['architecture/**'],
            },
          ],
          optionalLinks: [
            {
              label: 'Hosted JSON Schema (ytup.schema.json)',
              url: `${SITE_URL}${SITE_BASE}/schemas/ytup.schema.json`,
              description: 'JSON Schema for video.json editor completion and validation.',
            },
            {
              label: 'GitHub Repository',
              url: REPO_GITHUB_URL,
              description: 'Source code, releases, and AI agent skills.',
            },
          ],
        }),
      ],
    }),
  ],
});
