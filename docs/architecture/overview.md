# Architecture overview

Design goals, repository layout, upload and update pipelines, cancellation, resume state, machine-readable automation internals, and test coverage for `ytup`.

## Goals and scope

`ytup` is a .NET 11 command-line tool (distributed as both a .NET global tool and a Node.js native-binary npm package, with companion AI agent skills) for uploading, updating, and publishing YouTube videos from the terminal.

Core design goals:

- Upload, attach thumbnail, captions, and playlist, and publish or schedule in one command.
- Keep videos **private** until every earlier step succeeds.
- Resume from the failed or interrupted step on re-run, isolated per account/channel profile.
- Edit uploaded videos safely via read-merge-write diffs (`ytup update`) without clobbering unrelated fields.
- Validate locally against YouTube's limits before spending API quota.
- Support both human workflows (interactive prompts, CLI options, JSON metadata) and machine/agent automation (`--no-input`, `--yes`, scoped `--dry-run`, `--json`).
- Avoid the OAuth, token-storage, and file-handling vulnerabilities found in comparable tools (see [Security design](security.md)).

Out of scope: an MCP server, replacing an uploaded video's media file, end screens, cards, dubbed (multi-language) audio tracks, per-language thumbnails, and per-language tags (see [Unsupported by the public YouTube Data API v3](../reference/limits-and-quota.md#unsupported-by-the-public-youtube-data-api-v3)).

## Repository architecture

```mermaid
flowchart TB
    subgraph Agents[AI Agent Skills - skills/]
        Skills[ytup-setup, ytup-prepare, ytup-upload, ytup-update]
        Manifests[Cross-agent plugin and marketplace manifests]
    end
    subgraph Npm[npm Distribution - npm/]
        Launcher[ytup.js Node.js launcher]
    end
    subgraph Cli[YouTubeUpload.Cli - dotnet tool]
        Cmd[System.CommandLine commands]
        Ui[Spectre.Console prompts, tables, progress]
        JsonOut[Source-generated --json DTOs]
    end
    subgraph Core[YouTubeUpload.Core]
        Meta[Metadata: model, JSON context, schema, merge, validation]
        Prof[Profiles: names, config, identity, upload defaults]
        Up[Upload: planner, orchestrator, state store, IYouTubeClient]
        Upd[Update: patch, validator, planner, orchestrator]
        Sec[Security: app paths, protected files, input file guard, redactor]
        Auth[Auth: Google OAuth, token data store, client secrets]
        Api[Api: GoogleYouTubeClient]
    end
    Skills --> Launcher
    Skills --> Cmd
    Launcher --> Cmd
    Cmd --> Ui
    Cmd --> JsonOut
    Cmd --> Meta
    Cmd --> Prof
    Cmd --> Up
    Cmd --> Upd
    Cmd --> Auth
    Upd --> Up
    Upd --> Meta
    Upd --> Sec
    Up --> Sec
    Prof --> Sec
    Auth --> Prof
    Auth --> Sec
    Api --> Up
```

- **`src/YouTubeUpload.Core`**: metadata models (`VideoMetadata`, `PlaylistMetadata`), System.Text.Json source-generation context and JSON Schema exporter, video/playlist reference parsing, merging and validation, profile naming/config/defaults storage, upload, update, and playlist (`Playlists/`) planners and orchestrators, `IYouTubeClient` and `GoogleYouTubeClient`, OAuth, and security primitives.
- **`src/YouTubeUpload.Cli`**: System.CommandLine commands (`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), Spectre.Console prompts and renderers, source-generated `--json` output models (`CliJsonModels.cs` / `CliJsonContext.cs`), and `.NET tool` packaging.
- **`npm/`**: zero-dependency Node.js launcher (`@ytup/cli`) and packaging/smoke-test scripts that reuse the six self-contained RID binaries produced by `YouTubeUpload.Cli` (see [Distribution and release](distribution-and-release.md)).
- **`skills/`** and root plugin manifests: four self-contained Agent Skills (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`), references, Vally capability evals, and cross-agent marketplace/plugin manifests.
- **`website/`**: Astro + Starlight static documentation website deployed to GitHub Pages. A custom Content Layer loader (`website/src/loaders/ytupDocsLoader.ts`) reads `docs/` directly as its single source of truth, transforming relative links, callouts, synced install/shell tabs, Mermaid diagrams, and table scroll wrappers, while `sync-assets.mjs` publishes `/schemas/ytup.schema.json` and `/schemas/ytup-playlist.schema.json` and `starlight-llms-txt` generates `/llms*.txt`.
- **`tests/YouTubeUpload.Tests`**, **`npm/tests/`**, **`tests/skills/`**, and **`website/tests/`**: offline automated test suites across .NET and Node.js.

### Single tool identity (`AppName`)

The tool's name, `ytup`, is defined once as `AppName` in [`Directory.Build.props`](../../Directory.Build.props) and exposed to code via assembly metadata (`AppInfo`). It controls:

- the NuGet package ID, `ToolCommandName`, and CLI assembly name (`ytup.exe` / `ytup.dll`);
- the command name in `--help` usage lines and actionable hints (`"Run 'ytup auth login'"`);
- the settings folder `~/.ytup` and environment variable prefix (`YTUP_HOME`, `YTUP_CLIENT_SECRET`, `YTUP_PROFILE`);
- the schema file names (`ytup.schema.json`, `ytup-playlist.schema.json`), Windows DPAPI entropy, and API client application name.

`ytup` was available on NuGet, PyPI, crates.io, and Homebrew in December 2026; on npm, the server-side similarity filter blocks unscoped `ytup`, so the npm package is published as `@ytup/cli` while still exposing the `ytup` command. Changing `AppName` moves the settings folder and changes DPAPI entropy, making existing sign-ins and saved progress unreadable.

### Metadata model, schema, and sample fixture

- `VideoMetadata` and `PlaylistMetadata` are C# records deserialized via System.Text.Json source generation. Their JSON Schemas are generated from the same records using `System.Text.Json.Schema.JsonSchemaExporter`, annotated with descriptions and YouTube limits, and committed as [`schemas/ytup.schema.json`](../../schemas/ytup.schema.json) and [`schemas/ytup-playlist.schema.json`](../../schemas/ytup-playlist.schema.json). `SchemaTests` fails if either committed file drifts from its model.
- [`samples/video.json`](../../samples/video.json) provides a complete local upload dry-run fixture (10-second test video, `description.md`, `description-ko.md`, Korean localization, 1280×720 thumbnail, English and Korean captions, no expiring schedule), and [`samples/playlist.json`](../../samples/playlist.json) provides a local playlist dry-run fixture reusing the English and Korean description files. The video was generated with ffmpeg's `testsrc2` pattern and a 440 Hz tone:

  ```bash
  ffmpeg \
    -f lavfi -i testsrc2=size=1280x720:rate=30 \
    -f lavfi -i sine=frequency=440:sample_rate=48000 \
    -t 10 \
    -c:v libx264 -pix_fmt yuv420p \
    -c:a aac -b:a 128k \
    -movflags +faststart \
    video.mp4
  ```

## Upload flow

```mermaid
flowchart LR
    A[Validate] --> B[Summary + confirm]
    B --> C[Authorize scopes]
    C --> D[Upload as private<br/>resumable]
    D --> E[Thumbnail]
    E --> F[Captions]
    F --> G[Playlist]
    G --> H{Publish}
    H -->|public/unlisted| I[videos.update privacy]
    H -->|scheduled| J[videos.update private + publishAt]
    H -->|private| K[No change]
```

1. **Validate** the merged metadata locally (see [YouTube API limits and quota](../reference/limits-and-quota.md)).
2. **Plan**: compute remaining steps against saved progress, required OAuth scopes, and quota cost; show the summary and ask for confirmation (`--yes` skips confirmation; non-interactive runs without `--yes` refuse to upload).
3. **Upload** via `videos.insert` as a resumable upload in 8 MB chunks (10-minute timeout per chunk), always with `privacyStatus: private`. Sends `part=snippet,status` by default, or `part=snippet,status,localizations` when `localizations` is non-empty, with no extra API call.
4. **Thumbnail** via `thumbnails.set`.
5. **Captions** via `captions.insert`, one per track.
6. **Playlist** via `playlistItems.insert`.
7. **Publish**: for `public` or `unlisted`, fetch current status with `videos.list` and call `videos.update` with the new privacy; for a schedule, send `private` plus `publishAt` (re-checking that the timestamp is still in the future); for `private`, send nothing.
8. Print the watch URL and YouTube Studio URL (or emit JSON with `--json`).

Any failure stops execution before the publish step so the video stays private.

### Status field preservation

`videos.update` replaces the entire `status` part and resets omitted mutable fields. The publish step therefore copies every mutable field (`embeddable`, `license`, `publicStatsViewable`, `selfDeclaredMadeForKids`, `containsSyntheticMedia`) from `videos.list`, overriding only what you specified. On `videos.insert`, only specified fields are sent so unset booleans remain absent. `madeForKids` is read-only and never sent. `publishAt` is formatted as UTC RFC 3339 (`2028-01-15T00:00:00Z`) because the Google client library otherwise serializes offsets such as `+09`.

### Resume state and per-profile isolation

Progress is saved after every step under `~/.ytup`—never next to the video—because it can hold the resumable upload session URI, which acts as a bearer capability. State files use the same protection as OAuth tokens (see [Token and state storage](security.md#token-and-state-storage)):

- The `default` profile retains `~/.ytup/state/` and the legacy SHA-256 key of `(canonical path, size, last-write time)` so pre-profile state resumes without migration.
- Other profiles store state under `~/.ytup/profiles/<name>/state/` with the normalized profile name mixed into the key, allowing the same video file to be uploaded to multiple channels independently.
- Editing the video file changes its key and starts a new upload.
- Interrupted uploads resume from their saved session URI (starting a fresh upload if the session expired). Completed steps are skipped; thumbnails rerun when the file changes; caption tracks are keyed by `(language, name)`; publish reruns if target visibility or schedule changed.
- `--restart` ignores saved progress and deletes it only right before live upload begins, so `--restart --dry-run` or a declined confirmation preserves it.
- `UploadState` records per-field hashes (`title`, `description`, `tags`, `localizations`) plus applied `category`, `language`, status flags, and caption file fingerprints (`AppliedMetadataState`). Re-running `ytup upload` after editing any of those fields emits a warning with a ready-to-run `ytup update` command (older state files without recorded hashes produce no false warning).

## Update flow

`ytup update` edits an uploaded video through a 5-phase read-merge-write pipeline:

1. **Target resolution**: resolves `--video-id` (bare 11-char ID or supported YouTube URL), `--video <file>` (via saved `UploadState`), `--meta`'s `video` field (ignored when `--video-id` is set), or an interactive prompt.
2. **Precedence**: **CLI options > `--meta` JSON > current YouTube values** (or **interactive field selection > current YouTube values**). Profile upload defaults (`ytup defaults`) are intentionally omitted so single-field edits never overwrite existing video metadata.
3. **Phase 1 — Read (least privilege)**: connects with `youtube.readonly` (satisfied by `youtube.force-ssl`) and calls `videos.list(part=snippet,status,localizations)`. Emits a `channelMismatch` warning if the video's channel differs from the active profile's cached channel. When no edits are passed interactively, prints current values and launches Spectre's `MultiSelectionPrompt` (`PromptAsync`) pre-filled with current values. `captions.list` (`youtube.force-ssl`) and `playlistItems.list` (`youtube.readonly`) run lazily only when required by the final patch.
4. **Merge and diff**:
   - **`snippet`**: preserves `title`, `categoryId`, `description`, `tags`, `defaultLanguage`, and `defaultAudioLanguage` so YouTube doesn't reset `defaultAudioLanguage` to `en-US`. `--clear-description`/`--clear-tags` (or `""`/`[]` in `--meta`) clear optional fields.
   - **`status`**: preserves mutable fields and always sends current `privacyStatus` so forced-private and members-only videos don't fail with `403 forbiddenPrivacySetting`. Setting `--privacy` without `--publish-at` cancels an existing schedule.
   - **`localizations`**: merges case-insensitively by language. Removing the last non-default localization sends a map containing only the default language entry because YouTube ignores an empty `{}` map.
   - **Minimal parts**: sends only changed parts in a single `videos.update` call (50 units), or exits cleanly (`isNoOp: true`) if nothing differs.
   - **Thumbnail, captions, playlists**: skips unchanged `--meta` thumbnails/captions matching saved state fingerprints (overridden by CLI flags or `--force-thumbnail`); replaces matching non-ASR caption tracks via `captions.update` (enforcing 20 MiB) or adds new tracks via `captions.insert`; deduplicates playlist additions via `playlistItems.list` and removes matched items on `--remove-playlist`.
5. **Summary, `--dry-run`, confirmation, and Phase 2 — Write**: renders a before/after diff, read + write quota estimate, and permission status. `--dry-run` stops before writing. Before applying writes, `ytup` escalates scopes only if needed beyond the read client (`youtube.upload` for thumbnail-only; `youtube.force-ssl` for metadata, captions, or playlists), then synchronizes any matching local `UploadState`.

## Profiles, prompts, and cancellation

### Profile storage model

- Profile names follow case-insensitive, case-preserving kebab-case (`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`, max 64 chars, OS reserved device names rejected). Storage paths, token keys, and upload state keys use the lowercase canonical key while `profile.json` preserves user-entered display casing (`default` is always lowercase).
- Active profile lives in `~/.ytup/config.json`; per-profile cached identity (`accountEmail`, `channelId`, `channelTitle`, `channelHandle`) and upload defaults live in `~/.ytup/profiles/<name>/profile.json`. Reads never create directories or files, preserving zero-write guarantees for `--dry-run` and `auth status`.

### Description editor security and wait behavior

The interactive description editor resolves `$VISUAL`, then `$EDITOR`, then Notepad on Windows (`nano`, then `vi` elsewhere). Temporary files live in the user temp directory and are deleted afterwards. To prevent local binary hijacking (such as a planted `cmd.exe` or `notepad.exe` in a project directory), Notepad and `cmd.exe` launch by absolute system path with `NoDefaultCurrentDirectoryInExePath`, and `nano`/`vi` are resolved only from absolute `PATH` entries. If the editor exits within 2 seconds (e.g., VS Code without `--wait` or tabbed Notepad), `ytup` waits for Enter before reading the file.

### Cancellation (`ConsoleCancellation`)

Ctrl+C and SIGTERM cancel prompts, editor waits, browser sign-in waits, and API calls via a shared `CancellationToken`, restoring the terminal cursor and exiting quietly with code `130` (printing a resume hint if an upload already started). A second Ctrl+C within 500 ms is debounced; a later press exits immediately.

- `ConsoleCancellation` uses `PosixSignalRegistration`; System.CommandLine's built-in termination handler is disabled (`ProcessTerminationTimeout = null`) because a second signal while a command is running causes an unhandled exception.
- Every interactive prompt uses Spectre.Console's `PromptAsync(prompt, cancellationToken)` because synchronous `Prompt` blocks its thread and cannot be canceled.
- On Windows, the description editor starts in its own process group so Ctrl+C doesn't trigger `cmd.exe`'s `"Terminate batch job (Y/N)?"` prompt for batch-wrapper editors such as `code.cmd`.

## Machine-readable `--json` and scoped `--dry-run`

- **Scoped `--dry-run`**: attached only to mutating commands that preview file, state, or YouTube changes (`upload`, `update`, `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`) and omitted from read-only commands (`auth status`, `auth list`, `defaults show`, `validate`, `schema`), `auth login`, and `auth switch`. Non-mutating core inspection helpers (`PrivateFile.PreviewRemoveGroupAndOtherAccess`, `ClientSecretsInstaller.InspectPermissions`, `ClientSecretsInstaller.PreviewInvalidatedSignIns`, `ProfileStore.PreviewDeleteProfile`, `ProtectedTokenDataStore.CountAll`/`CountOrphans`) ensure dry-run previews and live mutations share the exact same logic without mutating `~/.ytup` or calling Google.
- **Machine-readable `--json`**: supported on every command except `schema`. Typed DTO records (`src/YouTubeUpload.Cli/Json/CliJsonModels.cs`) serialize via source-generated `CliJsonContext` (camelCase, `WhenWritingNull`, indented) directly to raw `CliEnvironment.Output` (stdout), keeping Spectre tables, prompts, and progress bars off stdout. Parse failures and exceptions emit a redacted `CliJsonErrorResponse` envelope (`command`, `ok: false`, `exitCode`, `error`, optional `hint`/`videoId`/`step`/`issues`) while preserving exact exit codes (`0`, `1`, `2`, `3`, `130`). Secrets and tokens are never part of any JSON DTO.

## Testing

All automated tests run completely offline against fakes—no test signs in or contacts YouTube:

- **`.NET` (`dotnet test`, xUnit v3 on Microsoft.Testing.Platform via `global.json`)**: covers JSON parsing and relative path resolution, merge precedence, every validation rule, schema drift (`SchemaTests`), scope planning and satisfaction, `UploadOrchestrator` and `UpdateOrchestrator` step order/diff/resume/status preservation against fake `IYouTubeClient`, protected token store, profile naming and case-preserving resolution, per-profile token/state/client isolation, cached identity, `ytup defaults`, `auth init` permission tightening and selective token invalidation, `InputFileGuard` (trailing dots/spaces, 8.3 names, junctions, symlinks, hard links, profile files), OAuth `state` verification and PKCE shape, secret redaction, package README and icon checks (`PackageReadmeTests`, `PackageIconTests`, `NpmPackageTests`), and end-to-end CLI runs including `auth`, `defaults`, `upload`, `update`, `--json`, scoped `--dry-run`, guided prompts, exit codes, and cancellation.
- **npm launcher (`node --test "npm/tests/*.test.mjs"`)**: covers platform/libc resolution, missing optional dependency diagnostics, exit code forwarding, and signal handling.
- **AI agent skills (`node --test "tests/skills/*.test.mjs"` + Vally)**: covers cross-agent manifest parity, version synchronization (`sync-skill-versions.mjs`), strict 1024×1024 PNG chunk validation, per-skill workflow/safety contracts, relative link resolution, static Vally specification/reference linting (`.github/scripts/lint-skills.mjs`), and strict Vally capability eval validation (`skills/*/evals/*/eval.yaml`).
- **Documentation website (`website/`)**: `npm --prefix website test` checks Markdown link/callout/tab/Mermaid/table transforms and locale-scoped font selection; `astro check` validates TypeScript/Astro types; `verify-build.mjs` checks all generated routes, section redirects, hosted schema byte parity, `/llms*.txt` outputs, Light-only rendering, font isolation, and internal heading anchors.

CI runs .NET and npm suites across Windows, macOS, and Ubuntu alongside 3-OS packed NuGet and npm smoke tests; live browser sign-in and real YouTube uploads remain a manual end-to-end check.
