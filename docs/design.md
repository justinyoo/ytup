# ytup design

`ytup` is a .NET 11 command-line tool that uploads a video to YouTube and publishes it, without clicking through YouTube Studio. You can drive it three ways:

- **Interactive**: run it in a terminal and answer prompts (title, description in your editor, tags, thumbnail, captions, privacy or schedule).
- **Options**: pass everything on the command line (`--title`, `--tags`, `--caption ko=ko.srt`, and so on).
- **JSON metadata**: describe the upload in a JSON file (`--meta video.json`) that VS Code completes and validates through a JSON Schema.

This document records the approved MVP design and the decisions made while building it.

## Goals and non-goals

Goals for the MVP:

- Upload, set the thumbnail, add captions, add to a playlist, then publish now or schedule, in one command.
- The video never becomes public or unlisted before every earlier step has succeeded.
- Re-running the same command after a failure resumes from the failed step, including an interrupted upload.
- Validate everything YouTube would reject before spending upload quota.
- Avoid the security problems found in comparable tools (see [Security design](#security-design)).

Out of scope for the MVP: an `update` command for existing videos, localizations (per-language titles and descriptions), and an MCP server.

## Commands

Each command runs as `ytup <command>`, for example `ytup auth login`.

| Command | Purpose |
|---|---|
| `auth init [file] [--keep] [--force] [--no-input]` | Install a downloaded Desktop app OAuth client file as the app folder's `client_secret.json`, readable only by the user, then delete the download. Without a file, offer the newest `client_secret*.json` in the Downloads folder, or fix the permissions of an installed client. |
| `auth login [--force-ssl] [--force] [--timeout <seconds>]` | Sign in with Google in the browser. Requests only `youtube.upload` unless `--force-ssl` is given. |
| `auth status` | Show the client secret location, whether you're signed in, and the granted scopes. Warns when other users can access the client secret file. Never prints token values. |
| `auth logout [--no-revoke]` | Revoke the grant at Google (best effort) and delete the local token. |
| `upload [options]` | Validate, confirm, upload, and publish. |
| `validate <meta.json>` | Check a metadata file against the schema and YouTube's limits. Exit code 0 means no errors. |
| `schema [--output <file>]` | Print (or write) the JSON Schema for metadata files. |

`auth login`, `auth status`, `auth logout`, `upload`, and `validate` accept `--client-secret <path>` (the input file guard needs to know where the client secret lives). `auth init` doesn't: its argument is the file to install, and it always installs into the app folder. Every command accepts `--verbose`.

### Option order

`--help` lists a command's options in the order the command adds them; System.CommandLine doesn't sort them. It moves its built-in `-?, -h, --help` (and `--version` on the root) after them, then adds the options every command inherits from the root: `-h` and `--verbose`.

The order follows the task, not the alphabet. POSIX lists options alphabetically unless that makes the description more confusing, but [clig.dev](https://clig.dev/#help) recommends showing the most common options first, and `dotnet` doesn't sort its options either. Each command adds its options in this order:

1. Positional arguments: what the command acts on. Help shows them in their own section.
2. Main options, in the order you decide them.
3. Detail options that most runs leave unset.
4. Run controls, such as `--no-input`, `--yes`, `--dry-run`, and `--force`.
5. Overrides of the setup, such as `--client-secret`.
6. Common options, added automatically: `-h` and `--verbose`.

In `upload`, the main options are the video and the metadata file, then the fields in the metadata file's order: details, attachments, and visibility. The status declarations, such as `--made-for-kids`, are the detail options. Commands are listed in the order you use them: `auth`, `upload`, then the `validate` and `schema` helpers. Group headings like `git`'s would need a custom help renderer, because System.CommandLine 3.0.0 keeps its `HelpBuilder` internal.

### `upload` options

| Option | JSON field | Notes |
|---|---|---|
| `--video, -v <file>` | `video` | Optional on the command line; can come from JSON or a prompt. It's an option rather than a positional argument, so every value has a name that matches its JSON field, and a value given to `--tags` or `--caption` is never taken for the video. |
| `--meta, -m <file>` | | JSON metadata file. |
| `--title, -t` | `title` | |
| `--description, -d` | `description` | |
| `--description-file` | `descriptionFile` | Text (`.txt`, `.md`) file holding the description. |
| `--tags` | `tags` | Separated by commas or spaces; repeatable. |
| `--category` | `category` | Category ID (`"28"`) or a well-known name (`"Science & Technology"`). |
| `--language` | `language` | BCP-47 code. Sets both `snippet.defaultLanguage` and `snippet.defaultAudioLanguage`. |
| `--thumbnail` | `thumbnail` | `.jpg`, `.jpeg`, or `.png`, at most 50 MB (2 MB for videos in the Movies category). |
| `--caption <lang>=<file>` | `captions[]` | Several at once (`ko=ko.srt en=en.vtt`) or repeated. Overrides JSON captions with the same language. |
| `--playlist` | `playlist` | Playlist ID or a playlist URL containing `list=`. |
| `--privacy` | `publish.privacy` | `private` (default), `unlisted`, or `public`. |
| `--publish-at` | `publish.at` | ISO 8601 date and time, for example `2026-12-01T09:00:00+09:00`. Schedules a public release. |
| `--made-for-kids <bool>` | `selfDeclaredMadeForKids` | Not sent unless set. |
| `--synthetic-media <bool>` | `containsSyntheticMedia` | AI disclosure. Not sent unless set. |
| `--embeddable <bool>` | `embeddable` | Not sent unless set. |
| `--public-stats-viewable <bool>` | `publicStatsViewable` | Not sent unless set. |
| `--license` | `license` | `youtube` or `creativeCommon`. Not sent unless set. |
| `--no-input` | | Never prompt. Missing required values are errors. |
| `--yes, -y` | | Skip the confirmation prompt. |
| `--dry-run` | | Validate and print the plan without signing in or uploading. |
| `--restart` | | Ignore saved progress for this video file and start a new upload. |

### Exit codes

| Code | Meaning |
|---|---|
| 0 | Success (including `--dry-run` and "nothing left to do"). |
| 1 | The upload or an API call failed, or you declined the confirmation. |
| 2 | Invalid input: bad metadata, a missing required value without prompts, or a missing `--yes` without prompts. |
| 3 | Authentication is required or failed. |
| 130 | Cancelled with Ctrl+C. Saved progress lets you resume. |

### Cancellation

Ctrl+C or SIGTERM cancels the running command: prompts, the wait for the description editor, the browser sign-in wait, and API calls all take the same cancellation token. The command then stops without an error message and exits with code 130. It shows the cursor again (selection prompts hide it) and ends the prompt's line. If the upload has started, it also prints a grey line saying that progress is saved and that running the same command again resumes. A second Ctrl+C within half a second counts as the same press; a later one ends the process at once, in case something doesn't respond to cancellation.

Cancelling the editor wait leaves the editor open. On Windows the editor runs in its own process group, so Ctrl+C doesn't reach it; otherwise, for a batch file editor such as `code.cmd` (`VISUAL=code --wait`), `cmd.exe` would stay behind and ask "Terminate batch job (Y/N)?".

`ConsoleCancellation` handles the signals with `PosixSignalRegistration`, and System.CommandLine's own handling is turned off (`ProcessTerminationTimeout = null`) because it throws an unhandled exception when a second signal arrives while the command is still running. Prompts use Spectre.Console's `PromptAsync`, because a synchronous prompt blocks its thread and can't be cancelled.

## Metadata

Example:

```json
{
  "$schema": "./ytup.schema.json",
  "title": ".NET으로 AI 앱 만들기",
  "tags": ["dotnet", "ai"],
  "thumbnail": "thumb.png",
  "captions": [{ "lang": "ko", "file": "ko.srt" }],
  "selfDeclaredMadeForKids": false,
  "publish": { "privacy": "public", "at": "2026-12-01T09:00:00+09:00" }
}
```

Other fields: `video`, `description`, `descriptionFile`, `category`, `language`, `playlist`, `containsSyntheticMedia`, `embeddable`, `publicStatsViewable`, `license`, and `captions[].name`.

- Relative paths in a JSON file resolve against the folder that contains the JSON file. Relative paths on the command line and in prompts resolve against the current directory.
- Unknown properties are errors, so a typo such as `titel` is caught instead of silently ignored. `$schema`, comments, and trailing commas are allowed.
- The model is a C# record (`VideoMetadata`) deserialized with System.Text.Json source generation. The JSON Schema is generated from the same model with `System.Text.Json.Schema.JsonSchemaExporter`, then annotated with descriptions and YouTube limits. `schema` prints it, and the generated file is committed as [`schemas/ytup.schema.json`](../schemas/ytup.schema.json). A test fails if the committed file drifts from the model.
- [`samples/video.json`](../samples/video.json) is a complete example with a 10-second test video, a description file, a 1280×720 thumbnail, and English and Korean captions. It leaves out a schedule (a fixed date would expire). The video is ffmpeg's `testsrc2` pattern with a 440 Hz tone: `ffmpeg -f lavfi -i testsrc2=size=1280x720:rate=30 -f lavfi -i sine=frequency=440:sample_rate=48000 -t 10 -c:v libx264 -pix_fmt yuv420p -c:a aac -b:a 128k -movflags +faststart video.mp4`.

## Value precedence and prompts

Values are merged field by field: **CLI options > JSON metadata > interactive prompts > defaults**. `description` and `descriptionFile` count as one field, so `--description` overrides a JSON `descriptionFile`. `--caption` entries replace JSON entries with the same language and keep the others. The publish decision is taken as a whole from one source, so `--privacy` or `--publish-at` replaces the JSON `publish` object instead of mixing, for example, `--privacy private` with a JSON schedule.

The tool prompts only when standard input and output are an interactive terminal and `--no-input` isn't set.

- **Guided mode**: if you pass no metadata (no `--meta` and no metadata options other than `--video`), the tool walks you through the file (unless `--video` gave it), title, description (opens your editor), tags, thumbnail, captions, and privacy or schedule. Optional prompts accept an empty answer.
- Otherwise it prompts only for required values that are still missing (the video file and the title).
- Without prompts, a missing required value is an error (exit code 2).

The description editor is `$VISUAL`, then `$EDITOR`, then Notepad on Windows (`nano`, then `vi`, elsewhere). The temporary file lives in the user's temp folder and is deleted afterwards. Editors start by absolute path from the temp folder: Notepad and `cmd.exe` (which runs a `$VISUAL` or `$EDITOR` command line) come from the system folder, `cmd.exe` runs with `NoDefaultCurrentDirectoryInExePath` so it doesn't look in the current folder, and `nano` or `vi` are found only in absolute `PATH` entries, so a planted `cmd.exe` or `notepad.exe` in a project folder never runs. If the editor returns within 2 seconds (it handed the file to an already open window, such as tabbed Notepad or VS Code without `--wait`), the tool waits for you to press Enter.

Defaults: privacy `private`. Every other optional field is left unset, so YouTube applies its own defaults.

## Validation

`validate`, `upload`, and `upload --dry-run` run the same checks before anything is uploaded:

| Field | Rule |
|---|---|
| `video` | Required. Exists, video extension allowlist, at most 256 GB. |
| `title` | Required. 1 to 100 characters, no `<` or `>`. |
| `description` | At most 5,000 characters (Unicode code points), no `<` or `>`. More than 5,000 UTF-8 bytes is a warning (see [YouTube API notes](#youtube-api-notes)). `description` and `descriptionFile` are mutually exclusive in one source. |
| `tags` | Combined length at most 500 characters, counted the way YouTube does: commas between tags count, and a tag containing a space counts two extra characters for the quotes. No `<`, `>`, or commas inside a tag. Warnings for tags YouTube accepts but silently drops: longer than 100 characters, a single ASCII or Latin-1 character, or a duplicate (a tag that differs only in case may be dropped too). |
| `thumbnail` | `.jpg`, `.jpeg`, or `.png` that also has a JPEG or PNG signature, at most 50 MB, or 2 MB when the category is Movies (`30`). |
| `captions` | Valid language code, caption extension allowlist (`.srt`, `.vtt`, `.sbv`, `.sub`, `.ttml`, `.dfxp`, `.scc`, `.smi`, `.sami`, `.stl`, `.cap`), at most 100 MB, no duplicate language and name pair. |
| `category` | Numeric ID or a well-known category name. |
| `language` | BCP-47 shaped code, such as `ko` or `en-US`. |
| `playlist` | Playlist ID shape, or a URL with a `list` parameter. |
| `publish.at` | In the future. Scheduling always ends in a public video, so `publish.privacy` must be `public` or unset when `publish.at` is set. |

Errors stop the command. Warnings are shown before the summary and don't stop an upload.

Every file input also goes through the input file guard described below.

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

1. **Validate** the merged metadata.
2. **Plan**: list the remaining steps, the OAuth scopes they need, and the quota they cost. Show the summary table and ask for confirmation (`--yes` skips it; without prompts and without `--yes` the tool refuses to upload).
3. **Upload** with `videos.insert` as a resumable upload in 8 MB chunks, always with `privacyStatus: private`, with a progress bar (plain progress lines when output isn't a terminal). Each chunk request may take up to 10 minutes, for slow connections.
4. **Thumbnail** with `thumbnails.set`.
5. **Captions** with `captions.insert`, one per track.
6. **Playlist** with `playlistItems.insert`.
7. **Publish**: for `public` or `unlisted`, read the current status with `videos.list` and send `videos.update` with the new privacy. For a schedule, send `private` plus `publishAt` (re-checking that the time is still in the future). For `private`, nothing is sent.
8. Print the watch URL and the YouTube Studio URL.

Any failure stops the run before the publish step, so the video stays private.

### Status fields

`videos.update` replaces the whole `status` part, and unspecified mutable fields would reset. The publish step therefore copies every mutable status field (`embeddable`, `license`, `publicStatsViewable`, `selfDeclaredMadeForKids`, `containsSyntheticMedia`) from the current status returned by `videos.list`, overriding only what you specified. On `videos.insert`, only fields you specified are sent; unset booleans stay absent instead of becoming `false`. `madeForKids` is read-only and never sent. `publishAt` is sent as RFC 3339 in UTC (`2026-12-01T00:00:00Z`), because the client library would otherwise format the offset as `+09`.

### Resume

Progress is saved after every step in a state file under the per-user app folder (`state/`), not next to the video, because it can hold the resumable upload session URI, which works like a capability. The file is protected the same way as tokens. The state key is a SHA-256 hash of the video's canonical path, size, and last-write time, so editing the video starts a new upload.

- If the upload session URI is saved but the upload didn't finish, the next run resumes that session. If the session has expired, it starts a new upload.
- Completed steps are skipped. The thumbnail step reruns if the thumbnail file changed; caption tracks are tracked by language and name; the publish step reruns if the requested privacy or schedule changed.
- When everything is done, the tool reports the existing video instead of uploading a duplicate. `--restart` ignores the saved progress and uploads the file as a new video; the saved progress is discarded only right before the upload starts, so `--restart --dry-run` or a declined confirmation keeps it. The earlier video stays on YouTube.
- Title, description, and tags are applied only by the upload step. Changing them after the video exists has no effect until an `update` command exists.

## Security design

The design avoids problems found in security reviews of porjo/youtubeuploader and eat-pray-ai/yutu.

### OAuth

- Google.Apis.Auth `PkceGoogleAuthorizationCodeFlow`: PKCE with S256, `access_type=offline`, `prompt=consent` (so a refresh token is always issued), and `include_granted_scopes=true` for incremental authorization.
- The redirect URI is the literal `http://127.0.0.1:<port>/authorize/` (`LocalServerCodeReceiver` with `CallbackUriChooserStrategy.ForceLoopbackIp`). We verified on Windows that `HttpListener` (http.sys) then listens on `127.0.0.1` only and refuses connections to the LAN address; on other platforms the managed listener binds the literal address.
- `state`: Google.Apis.Auth's installed-app flow doesn't set or check `state`. The tool wraps the receiver, sets a 256-bit value from `RandomNumberGenerator`, and rejects a callback whose `state` doesn't match (constant-time comparison).
- The login wait has a timeout (5 minutes by default, `--timeout`) and honors Ctrl+C.
- The OAuth client is a **Desktop app** client whose `client_secret.json` you download. A Web application client is rejected.
- The browser URL is also printed, so you can open it yourself if no browser starts (it holds no secret).

### Least privilege

- By default only `https://www.googleapis.com/auth/youtube.upload` is requested. It covers `videos.insert` and `thumbnails.set`.
- `https://www.googleapis.com/auth/youtube.force-ssl` is requested only when a run still needs captions, a playlist, or the publish/schedule update (or `auth login --force-ssl`). The summary shows which steps need it, and the tool says so before opening the browser.
- The tool never requests the `youtube` or `youtubepartner` scopes.
- Google's consent screen lets you untick scopes, so after sign-in the tool checks the granted scopes and fails clearly if a needed one is missing.
- In `--no-input` mode the tool never opens a browser; it fails with exit code 3 and tells you to run `auth login`.

### Token and state storage

- Everything lives in one per-user app folder, `.ytup` in the home directory, on every platform: `%USERPROFILE%\.ytup` on Windows and `$HOME/.ytup` on macOS and Linux. One location means the same setup instructions and scripts everywhere, so the tool deliberately doesn't use `%APPDATA%` or `XDG_CONFIG_HOME`. On Windows the folder inherits the profile's ACL (the user, SYSTEM, and Administrators). `YTUP_HOME` (an absolute path) overrides the location.
- Tokens are stored through a custom `IDataStore` in `tokens/`, encrypted with DPAPI (`CurrentUser`, with app-specific entropy) on Windows, and written with mode `0600` in a `0700` folder elsewhere. Writes are atomic (temporary file, then rename). Nothing is written to the current directory, and the library's default `FileDataStore` is never used.
- The default `client_secret.json` location is the same app folder, `~/.ytup/client_secret.json`. `--client-secret` or `YTUP_CLIENT_SECRET` overrides it.
- `auth init` installs the client secret. It reads the downloaded file once (at most 64 KB), checks that it's a Desktop app client, and writes the same bytes atomically (a new `0600` temporary file, then a rename). Without a file argument, it offers the newest `client_secret*.json` in the Downloads folder: the Downloads known folder on Windows, which follows OneDrive or a moved folder, and `XDG_DOWNLOAD_DIR` or `~/Downloads` elsewhere.
  - The file stays plain JSON, because Google's client library reads it and a Desktop app's client secret isn't confidential. On Windows it relies on the profile's ACL.
  - On macOS and Linux, `auth init` removes group and other access from the file and from the app folder. It always tightens `~/.ytup`, but a `YTUP_HOME` folder only when it holds nothing but ytup's files, since that variable could point to a shared folder; otherwise it warns.
  - Replacing a client with a different client ID needs confirmation or `--force`, and deletes the local tokens, which the new client can't refresh. A new secret for the same client ID keeps them.
  - `auth status` reports group or other access to the client secret file and, for the installed file, to the app folder.
- The folder's location doesn't affect decryption (the DPAPI entropy comes from `AppName`, and file names don't depend on the folder), so moving the folder keeps sign-ins and saved progress.

### No secrets in output

- Tokens, authorization codes, and client secrets are never printed or logged, including with `--verbose`.
- The Google client library's logger stays at its default `NullLogger`, because the library logs the authorization code at debug level and the resumable upload session URI at error level. There is no HTTP request or response dumping.
- Parse failures of `client_secret.json` or the token store report a generic message and never include the parser's message, which could echo the value.
- All error output goes through a redactor that masks anything shaped like an access token, refresh token, authorization code, or client secret, as a last line of defense.

### Input files

Every file input (video, thumbnail, captions, description file, metadata file) is opened through an input file guard:

- A per-type **extension allowlist**, checked on the path you gave and on the resolved final path. There is no denylist.
- The guard opens the file, then identifies the **actually opened file**: on Windows with `GetFinalPathNameByHandleW` and the volume serial number plus 128-bit file ID (`GetFileInformationByHandleEx` with `FileIdInfo`, which also works on ReFS and Dev Drive); on Linux through `/proc/self/fd`; elsewhere by resolving symbolic links. It refuses the file if it is the client secret file or any file in the app folder (tokens and state). Comparing the opened file defeats trailing dots or spaces, 8.3 short names (`YOUTUB~1.JSO`), symbolic links, and junctions, and on Windows also hard links (the file ID matches).
- The same open handle is used for the upload (read sharing only), so the checked file is the uploaded file. Thumbnails must also carry a JPEG or PNG signature, and the upload step refuses a video whose size or last-write time changed since validation.

### Supply chain

- Central Package Management (`Directory.Packages.props`) with NuGet lock files; CI restores in locked mode.
- `nuget.config` uses only nuget.org, with package source mapping.
- NuGet Audit covers direct and transitive packages; CI treats warnings, including vulnerable-package warnings, as errors.
- Dependabot updates NuGet packages (in one grouped pull request a week), the .NET SDK, and GitHub Actions. Dependabot doesn't regenerate the lock files of projects that reference the updated project ([dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950)), so before merging a NuGet update, run `dotnet restore --force-evaluate` on its branch and push the changed lock files.
- Every GitHub Action is pinned to a full commit SHA, and workflows declare least-privilege `permissions`.
- CI packs the tool, installs the package with `--source` (which replaces every package source with the local folder) and a pinned version, smoke-tests it, and uploads it as a workflow artifact. The README's install instructions also use `--source`, because the `ytup` ID isn't reserved on nuget.org and `--add-source` would let a higher version there win. A separate job attests build provenance with `actions/attest-build-provenance` on pushes to `main`; it runs only while the repository is public, because GitHub supports attestations in private repositories only on GitHub Enterprise Cloud. Nothing is published to nuget.org and no GitHub release is created.

## Architecture

```mermaid
flowchart TB
    subgraph Cli[YouTubeUpload.Cli - dotnet tool]
        Cmd[System.CommandLine commands]
        Ui[Spectre.Console prompts, tables, progress]
    end
    subgraph Core[YouTubeUpload.Core]
        Meta[Metadata: model, JSON context, schema, merge, validation]
        Up[Upload: planner, orchestrator, state store, IYouTubeClient]
        Sec[Security: app paths, protected files, input file guard, redactor]
        Auth[Auth: Google OAuth, token data store, client secrets]
        Api[Api: GoogleYouTubeClient]
    end
    Cmd --> Meta
    Cmd --> Up
    Cmd --> Auth
    Up --> Sec
    Auth --> Sec
    Api --> Up
```

- `src/YouTubeUpload.Core`: the metadata model and its JSON context and schema, merging and validation, the upload planner and orchestrator, the `IYouTubeClient` abstraction and its Google implementation, OAuth, and the security primitives.
- `src/YouTubeUpload.Cli`: commands, prompts, rendering, and packaging as the dotnet tool.
- `tests/YouTubeUpload.Tests`: xUnit v3 tests on Microsoft.Testing.Platform. The orchestrator is tested against a fake `IYouTubeClient`; no test signs in or calls YouTube.

The tool's name, `ytup`, is defined once, as `AppName` in `Directory.Build.props`, and reaches the code as assembly metadata that `AppInfo` reads. It sets:

- the package ID, `ToolCommandName`, and the CLI's assembly name, so `dotnet build` produces `ytup.exe` and `ytup.dll`;
- the name in the help's usage line and the command in hints such as "Run 'ytup auth login'";
- the settings folder `~/.ytup` and the environment variable prefix (`YTUP_HOME`, `YTUP_CLIENT_SECRET`);
- the schema file name (`ytup.schema.json`), the DPAPI entropy, and the API client's application name.

`ytup` wasn't taken on NuGet, npm, PyPI, crates.io, or Homebrew in December 2026. Changing `AppName` moves the settings folder and changes the DPAPI entropy, so existing sign-ins and saved progress become unreadable.

## YouTube API notes

| Call | Scope used | Quota |
|---|---|---|
| `videos.insert` | `youtube.upload` | Own bucket since June 2026: 100 calls a day by default |
| `thumbnails.set` | `youtube.upload` | 50 units |
| `captions.insert` | `youtube.force-ssl` | 400 units |
| `playlistItems.insert` | `youtube.force-ssl` | 50 units |
| `videos.list` | `youtube.force-ssl` | 1 unit |
| `videos.update` | `youtube.force-ssl` | 50 units |

Other methods share 10,000 units a day. The summary shows the estimate for the steps that will run.

- `status.publishAt` is valid only with `privacyStatus: private` and must be in the future.
- Custom thumbnails require a verified channel; the tool reports YouTube's error with that hint. Since September 14, 2026 they can be up to 50 MB, except 2 MB for videos in the Movies category.
- The description limit is unsettled. The Data API reference gave it as 5,000 bytes (the revision history entry that introduced the limits, and the reference as of November 2026); the current reference, last updated December 3, 2026, says 5,000 characters, as YouTube Help does, and the revision history records no behavior change. The tool therefore errors above 5,000 characters and only warns above 5,000 UTF-8 bytes, and an `invalidDescription` error suggests shortening the description to 5,000 bytes. A live upload of a long Korean description settles which unit applies.
- YouTube checks the 500-character tag limit before filtering, then silently drops tags longer than 100 characters, single-character ASCII or Latin-1 tags, and duplicates. The tool warns about them.
- End screens and cards can't be set through the API.
- With the OAuth consent screen in **Testing** status, refresh tokens expire after 7 days. The tool detects `invalid_grant` and asks you to sign in again.

## Testing

`dotnet test` (Microsoft.Testing.Platform, enabled in `global.json`) covers: JSON parsing and path resolution, precedence, every validation rule, schema drift, scope planning, the orchestrator order and resume behavior against a fake client, status field preservation, the protected token store, installing the OAuth client file with `auth init` (owner-only permissions, the Downloads offer, and the replacement rules), the input file guard (trailing dots and spaces, 8.3 names, junctions, symbolic links, and hard links; tests skip what the platform or file system doesn't support), the OAuth `state` check and PKCE request shape, the redactor, and the CLI end to end with a fake YouTube connection, including guided prompts, options over JSON, exit codes, cancellation, and `--dry-run`. CI builds and runs the tests on Windows, macOS, and Ubuntu. Live sign-in and real uploads are left to a manual end-to-end test.
