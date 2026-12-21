# @ytup/cli (`ytup`)

`ytup` is a command-line tool that uploads, updates, and publishes YouTube videos from the terminal, without clicking through YouTube Studio. You can drive it three ways:

- **Interactive**: run `ytup upload` or `ytup update` and answer the prompts. The description opens in your editor.
- **Options**: pass the title, tags, localizations, thumbnail, captions, playlist, and privacy or schedule on the command line.
- **JSON metadata**: keep the metadata in a JSON file with schema-backed completion and validation in VS Code.

Every upload is validated against YouTube's limits first, uploaded as **private**, then gets its thumbnail, captions, and playlist, and only then becomes public or unlisted (or is scheduled). If anything fails, the video stays private, and running the same command again resumes where it stopped, including an interrupted upload. You can also edit uploaded videos with `ytup update`, and manage multiple Google accounts and YouTube channels with named **profiles** (`auth login --profile`, `auth switch --profile`, `auth list`) and per-profile upload defaults (`ytup defaults`).

## Requirements

- [Node.js 22 LTS](https://nodejs.org/) or later on Windows, macOS, or glibc-based Linux such as Debian or Ubuntu (`x64`/`arm64`). No .NET runtime is required—npm automatically installs only the self-contained native binary for your platform through `optionalDependencies`, without running a `postinstall` script.
- For Alpine Linux (musl) or other platforms, install the [.NET tool package](https://www.nuget.org/packages/ytup) instead (`dotnet tool install --global ytup`), which falls back to the framework-dependent package (requires the .NET 11 runtime or later).
- A Google account with a YouTube channel, and a Google Cloud project you control (see [Google Cloud setup](https://github.com/justinyoo/ytup/blob/main/docs/google-cloud-setup.md)).

## Install

Install `@ytup/cli` globally from npm to make the `ytup` command available:

```bash
npm install --global @ytup/cli
ytup --help
```

- To update, run `npm update --global @ytup/cli`.
- To remove, run `npm uninstall --global @ytup/cli`.
- To run without installing:

```bash
npx @ytup/cli --help
npx @ytup/cli upload --video my-video.mp4
```

- Both the npm package and the [.NET tool](https://www.nuget.org/packages/ytup) share the same settings folder (`~/.ytup`), so sign-ins, profiles, upload defaults, and saved progress carry over automatically. If both are installed, `PATH` order determines which `ytup` runs.

## Quickstart

```bash
# Preview the validation and upload plan without signing in or uploading
ytup upload --video my-video.mp4 --title "My video" --dry-run

# Once: create a Desktop app OAuth client (Google Cloud setup guide), then
ytup auth init
ytup auth login

# Upload your video; ytup asks for the rest
ytup upload --video my-video.mp4

# Preview an edit to an uploaded video without writing anything (requires a sign-in)
ytup update --video-id https://youtu.be/<video-id> --title "Updated title" --dry-run
```

To drive uploads with a schema-validated JSON file:

```bash
ytup schema --output ytup.schema.json
ytup validate video.json --json
ytup upload --video my-video.mp4 --meta video.json --dry-run --no-input --json
```

## AI agent skills

Install `ytup`'s four AI agent skills (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`) in GitHub Copilot CLI:

```bash
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

See the [Skills installation guide](https://github.com/justinyoo/ytup/blob/main/docs/skills-installation-guide.md) for individual skill installation, `npx skills`, Claude Code, Codex, Cursor, and Gemini CLI.

## Security

- **OAuth & least privilege**: Uses a Desktop app client with PKCE (S256), a `127.0.0.1` loopback redirect with checked `state`, and a 5-minute timeout. By default, `auth login` requests `youtube.force-ssl`, `openid`, and `email` so uploads, channel display, captions, playlists, and publishing work in one sign-in. Pass `--upload-only` to request only `youtube.upload`, `youtube.readonly`, `openid`, and `email` for private uploads and thumbnails. `ytup` never requests `youtube` or `youtubepartner`.
- **Token & file protection**: Tokens, upload progress, profile configuration, and `client_secret.json` live in `~/.ytup` (DPAPI on Windows; `0600` in a `0700` folder elsewhere). Secrets are never printed, even with `--verbose`, and input files are checked against per-type allowlists and the settings folder.
- See [Security design](https://github.com/justinyoo/ytup/blob/main/docs/design.md#security-design) for details, and [Revoking access](https://github.com/justinyoo/ytup/blob/main/docs/google-cloud-setup.md#revoking-access) to sign out or remove the app.

## Documentation and feedback

- [Google Cloud setup](https://github.com/justinyoo/ytup/blob/main/docs/google-cloud-setup.md) — create and install your OAuth client, troubleshoot sign-in, or revoke access
- [Usage guide](https://github.com/justinyoo/ytup/blob/main/docs/usage.md) — commands, options, JSON metadata, scripts, exit codes, resuming, and limits
- [Design](https://github.com/justinyoo/ytup/blob/main/docs/design.md) — architecture, upload flow, and security design
- [Source code and issues](https://github.com/justinyoo/ytup) — report bugs, request features, or browse sample files
- [Contributing](https://github.com/justinyoo/ytup/blob/main/CONTRIBUTING.md) — build, test, pack, lock files, and schema regeneration
- [License (MIT)](https://github.com/justinyoo/ytup/blob/main/LICENSE)
