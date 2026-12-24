# ytup documentation

English | [한국어](ko-kr/README.md) | [日本語](ja-jp/README.md) | [简体中文](zh-cn/README.md) | [Español](es-es/README.md) | [Português (Brasil)](pt-br/README.md)

Documentation for `ytup`, organized by the Diátaxis framework: start with setup, follow task-oriented guides, look up exact command and schema rules in reference docs, or inspect the architecture and security design.

## Getting started

- [Quickstart](getting-started/quickstart.md) — preview with `--dry-run`, install your OAuth client, sign in, and run your first upload or update
- [Installation](getting-started/installation.md) — install via npm or .NET, run without installing (`npx` / `dnx`), or build from source
- [Google Cloud setup](getting-started/google-cloud-setup.md) — create and install a Desktop app OAuth client, configure multiple accounts, troubleshoot sign-in, or revoke access

## Guides

- [Uploading videos](guides/uploading.md) — interactive prompts, CLI options, JSON metadata, resuming, and `--restart`
- [Updating uploaded videos](guides/updating.md) — edit metadata, localizations, thumbnails, captions, playlists, and visibility with before/after diffs
- [Managing playlists](guides/playlists.md) — list, inspect, create, and update playlists, and add, remove, or reorder playlist videos
- [Profiles and upload defaults](guides/profiles-and-defaults.md) — manage multiple Google accounts and YouTube channels with reusable per-profile defaults
- [Localized titles and descriptions](guides/localizations.md) — author, merge, update, and remove multilingual metadata
- [Scripts and automation](guides/automation.md) — `--no-input`, `--yes`, scoped `--dry-run`, machine-readable `--json` output, and exit codes
- [Using with AI agents](guides/ai-agent-skills.md) — install and use the `ytup` Agent Skills in GitHub Copilot CLI, Claude Code, Codex, Cursor, and Gemini CLI

## Reference

- [Commands and options](reference/commands.md) — per-command option tables (`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), common options, environment variables, option ordering, and exit codes
- [JSON metadata and schema](reference/metadata-schema.md) — metadata file structure, field merge precedence, path resolution, and VS Code schema completion
- [YouTube API limits and quota](reference/limits-and-quota.md) — validation rules, tag and description quirks, caption limits, daily quota and OAuth scope table, and API limitations

## Architecture and security

- [Architecture overview](architecture/overview.md) — repository components (`.NET`, `npm/`, `skills/`, `website/`), upload and update pipelines, cancellation, resume state, `--json`/`--dry-run` design, and testing
- [Security design](architecture/security.md) — OAuth PKCE and `state`, least privilege, DPAPI/`0600` storage, secret redaction, and `InputFileGuard`
- [Distribution and release](architecture/distribution-and-release.md) — supply chain, NuGet RID and npm native packaging, CI/CD, Trusted Publishing, and multi-agent skill distribution
