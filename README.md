# <img src="assets/icon.svg" alt="" width="32" height="32" align="absmiddle" /> ytup

English | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

[![npm version](https://img.shields.io/npm/v/%40ytup%2Fcli?logo=npm&label=npm)](https://www.npmjs.com/package/@ytup/cli)
[![npm downloads](https://img.shields.io/npm/d18m/%40ytup%2Fcli?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/@ytup/cli)
[![NuGet version](https://img.shields.io/nuget/v/ytup?logo=nuget&label=NuGet)](https://www.nuget.org/packages/ytup)
[![NuGet downloads](https://img.shields.io/nuget/dt/ytup?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/ytup)
[![GitHub stars](https://img.shields.io/github/stars/justinyoo/ytup?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/ytup)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

`ytup` is a .NET 11 command-line tool that uploads, updates, and publishes YouTube videos from the terminal, without clicking through YouTube Studio. You can drive it three ways:

- **Interactive**: run `ytup upload` or `ytup update` and answer the prompts. The description opens in your editor.
- **Options**: pass the title, tags, localizations, thumbnail, captions, playlist, and privacy or schedule on the command line.
- **JSON metadata**: keep the metadata in a JSON file with schema-backed completion and validation in VS Code.

Every upload is validated against YouTube's limits first, uploaded as **private**, then gets its thumbnail, captions, and playlist, and only then becomes public or unlisted (or is scheduled). If anything fails, the video stays private, and running the same command again resumes where it stopped, including an interrupted upload. You can also edit uploaded videos with `ytup update`, and manage multiple Google accounts and YouTube channels with named **profiles** (`auth login --profile`, `auth switch --profile`, `auth list`) and per-profile upload defaults (`ytup defaults`).

## Documentation quick links

- [Documentation website](https://justinyoo.github.io/ytup/) — searchable Astro Starlight site with synced install tabs, [hosted JSON Schema](https://justinyoo.github.io/ytup/schemas/ytup.schema.json), and [`/llms.txt`](https://justinyoo.github.io/ytup/llms.txt)
- [Documentation hub](docs/README.md) — full Diátaxis index on GitHub (Getting started, Guides, Reference, Architecture)
- [Google Cloud setup](docs/getting-started/google-cloud-setup.md) — create and install your OAuth client, troubleshoot sign-in, or revoke access
- [Commands and options](docs/reference/commands.md) — per-command option tables (`auth`, `defaults`, `upload`, `update`, `validate`, `schema`), common options, environment variables, and exit codes
- [Scripts and automation](docs/guides/automation.md) — `--no-input`, `--yes`, scoped `--dry-run`, and machine-readable `--json` examples
- [Using with AI agents](docs/guides/ai-agent-skills.md) — install and use `ytup` AI agent skills in GitHub Copilot CLI, Claude Code, Codex, Cursor, and Gemini CLI
- [Architecture and security](docs/architecture/overview.md) — repository design, upload/update flows, [security design](docs/architecture/security.md), and [release pipeline](docs/architecture/distribution-and-release.md)
- [Contributing](CONTRIBUTING.md) — build, test, pack, lock files, skill linting, and schema regeneration

## Requirements

- **Runtime (choose one)**:
  - [Node.js 22 LTS](https://nodejs.org/) or later (for npm): works on Windows, macOS, and glibc-based Linux such as Debian or Ubuntu (`x64`/`arm64`).
  - [.NET 10 SDK](https://dotnet.microsoft.com/download) or later (for NuGet): the platform-specific packages (`x64`/`arm64` on Windows, macOS, and glibc-based Linux) are self-contained, so no separate .NET 11 runtime is needed. Other platforms, including Alpine Linux (musl), use the framework-dependent fallback and require the .NET 11 runtime or later.
- Building from source requires the .NET 11 SDK.
- A Google account with a YouTube channel, and a Google Cloud project you control (see [Google Cloud setup](docs/getting-started/google-cloud-setup.md)).

## Install

### Using npm (Node.js 22+)

Install `@ytup/cli` globally from [npmjs.com](https://www.npmjs.com/package/@ytup/cli) to make the `ytup` command available:

```bash
npm install --global @ytup/cli
ytup --help
```

- To update, run `npm update --global @ytup/cli`. To remove, run `npm uninstall --global @ytup/cli`.
- To run without installing, use `npx -y @ytup/cli --help` (see [Running without installing](docs/getting-started/installation.md#running-without-installing)).
- npm installs only the self-contained native binary for your OS and CPU through `optionalDependencies` (`@ytup/*`), without running a `postinstall` script.

### Using .NET (.NET 10 SDK+)

Install `ytup` as a global .NET tool from [nuget.org](https://www.nuget.org/packages/ytup):

```bash
dotnet tool install --global ytup
ytup --help
```

- To update, run `dotnet tool update --global ytup`. To remove the tool, run `dotnet tool uninstall --global ytup`.
- To run without installing (.NET 10 SDK or later), use `dnx ytup -- --help` (see [Running without installing](docs/getting-started/installation.md#running-without-installing)).
- If your shell can't find `ytup`, open a new terminal and check that `~/.dotnet/tools` is on your `PATH`.
- To test a local build from a clone instead of nuget.org, pack and run with `dnx ytup --source ./artifacts/packages --prerelease -- --help` (see [Contributing](CONTRIBUTING.md) for local `dotnet tool` and npm smoke testing).

Both installation methods share the same settings folder (`~/.ytup`), so sign-ins, profiles, upload defaults, and saved progress carry over automatically. If both are installed, `PATH` order determines which `ytup` runs.

## Quickstart

```bash
# Try the sample first: no Google setup or sign-in needed
ytup upload --meta samples/video.json --dry-run

# Once: create a Desktop app OAuth client (docs/getting-started/google-cloud-setup.md), then
ytup auth init
ytup auth login

# Upload your own video; ytup asks for the rest
ytup upload --video my-video.mp4

# Edit an uploaded video's metadata, localizations, thumbnail, captions, playlists, or visibility
ytup update --video-id https://youtu.be/<video-id> --title "Updated title" --dry-run
```

- `upload --dry-run` needs neither a client secret nor a sign-in: with an empty `YTUP_HOME`, it prints the plan, exits with 0, and writes nothing to the settings folder. By contrast, `update --dry-run` signs in to read the video's current values before showing the diff. Mutating `auth` (`init`, `logout`, `remove`) and `defaults` (`set`, `clear`) commands also support `--dry-run`, and agent and script workflows can pass `--json` for machine-readable output (see [Scripts and automation](docs/guides/automation.md)).
- The `ytup upload --video my-video.mp4` step uploads your own video interactively rather than the sample. The sample sets a custom thumbnail, which requires a [verified channel](https://www.youtube.com/verify); on an unverified channel, the run stops at the thumbnail step and leaves the video private.

## AI agent skills

`ytup` ships four focused AI agent skills under [`skills/`](skills/) that guide coding agents through OAuth and profile setup, local metadata authoring, safe dry-run-gated uploads, and live video updates using `--no-input`, `--dry-run`, and `--json`.

| Skill | Description |
| --- | --- |
| [`ytup-setup`](skills/ytup-setup/README.md) | Detect or install `ytup`, guide Google Cloud Desktop OAuth setup, manage profiles and per-profile upload defaults, and troubleshoot authentication issues. |
| [`ytup-prepare`](skills/ytup-prepare/README.md) | Draft and validate `video.json`, `description*.md`, chapters, tags, captions, and multilingual `localizations` locally with zero API quota. |
| [`ytup-upload`](skills/ytup-upload/README.md) | Verify target profile and channel, preview `upload --dry-run --json`, obtain explicit approval, and upload, schedule, or resume videos. |
| [`ytup-update`](skills/ytup-update/README.md) | Preview the before/after diff and quota with `update --dry-run --json`, obtain explicit approval, and edit uploaded YouTube videos. |

### Install with GitHub Copilot CLI

Add this repository as a marketplace and install the complete `ytup` collection plugin:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

Or browse and install an individual skill plugin (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`):

```sh
copilot plugin marketplace browse ytup
copilot plugin install ytup-prepare@ytup
```

Choose either the complete collection (`ytup@ytup`) or individual plugins to avoid duplicate installations. For `npx skills`, local checkouts, and native installation in **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor**, and **Gemini CLI**, see [Using with AI agents](docs/guides/ai-agent-skills.md).

## Security

- **OAuth & least privilege**: Uses a Desktop app client with PKCE (S256), a `127.0.0.1` loopback redirect with checked `state`, and a 5-minute timeout. By default, `auth login` requests `youtube.force-ssl`, `openid`, and `email` so uploads, channel display, captions, playlists, and publishing work in one sign-in. Pass `--upload-only` to request only `youtube.upload`, `youtube.readonly`, `openid`, and `email` for private uploads and thumbnails. `ytup` never requests `youtube` or `youtubepartner`.
- **Token & file protection**: Tokens, upload progress, profile configuration, and `client_secret.json` live in `~/.ytup` (DPAPI on Windows; `0600` in a `0700` folder elsewhere). Secrets are never printed, even with `--verbose`, and input files are checked against per-type allowlists and the settings folder.
- See [Security design](docs/architecture/security.md) for details, and [Revoking access](docs/getting-started/google-cloud-setup.md#revoking-access) to sign out or remove the app.

## License

[MIT](LICENSE)
