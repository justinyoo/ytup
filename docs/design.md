# ytup design

`ytup` is a .NET 11 command-line tool that uploads a video to YouTube and publishes it, without clicking through YouTube Studio. You can drive it three ways:

- **Interactive**: run it in a terminal and answer prompts (title, description in your editor, tags, thumbnail, captions, privacy or schedule).
- **Options**: pass everything on the command line (`--title`, `--tags`, `--caption en=en.srt`, and so on).
- **JSON metadata**: describe the upload in a JSON file (`--meta video.json`) that VS Code completes and validates through a JSON Schema.

This document records the approved MVP design and the decisions made while building it.

## Goals and non-goals

Goals for the MVP:

- Upload, set the thumbnail, add captions, add to a playlist, then publish now or schedule, in one command.
- The video never becomes public or unlisted before every earlier step has succeeded.
- Re-running the same command after a failure resumes from the failed step, including an interrupted upload.
- Validate everything YouTube would reject before spending upload quota.
- Avoid the security problems found in comparable tools (see [Security design](#security-design)).

Out of scope: an MCP server, replacing an uploaded video's media file (`videos.update` doesn't accept media), dubbed (multi-language) audio tracks, and per-language thumbnails. Neither dubbed audio nor per-language thumbnails has a public YouTube Data API v3 endpoint (checked against discovery revision `20261218` and `Google.Apis.YouTube.v3` 1.79.0.4355).

## Commands

Each command runs as `ytup <command>`, for example `ytup auth login`. See [Usage](usage.md#commands) for the full command list.

`auth login`, `auth status`, `auth logout`, `auth remove`, `upload`, `update`, and `validate` accept `--client-secret <path>` (the input file guard needs to know where the client secret lives). `auth init` doesn't: its argument is the file to install, and it installs either the shared `~/.ytup/client_secret.json` or, with `--profile <name>`, a per-profile `~/.ytup/profiles/<name>/client_secret.json`. Profile-aware commands (`auth init`, `auth login`, `auth switch`, `auth status`, `auth logout`, `auth remove`, `defaults`, `defaults show`, `defaults set`, `defaults clear`, `upload`, and `update`) accept `--profile <name>` (required on `auth switch` and `auth remove`), and `YTUP_PROFILE` sets it for a shell. Every command accepts `--verbose`.

### Profiles

- **Naming and casing**: Profile names are case-insensitive, case-preserving kebab-case identifiers (`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`, up to 64 characters; leading digits are allowed; reserved OS device names are rejected). Storage paths, token keys, and upload state keys use the lowercase canonical key for cross-platform consistency, while `profile.json` preserves the user-entered display name (`default` is always lowercase).
- **Resolution precedence**: `--profile` > `YTUP_PROFILE` > active profile in `config.json` (set automatically on first `auth login` or changed via `auth switch`, falling back to `default` when a legacy `default` sign-in exists).
- **`default` as a regular profile**: `default` isn't a permanent built-in profile. It's simply the suggested name on first sign-in (`default`, then `default-1`, `default-2`, … when adding profiles) and is auto-detected for existing legacy tokens without migration.
- **Login and switching**: On first `auth login` without `--profile`, interactive runs prompt for a profile name and make it active. When the active profile is expired or signed out, `auth login` signs it back in directly. When it's already signed in, interactive runs offer a 3-choice menu (cancel, add a new profile, or re-sign in). When signing into a non-active profile, `--switch` makes it active immediately; interactive runs without `--switch` prompt `Switch active profile to '<name>'? [y/N] (N)`. `auth switch --profile <name>` rejects unknown profiles to prevent typos.
- **Listing, status, logout, and removal**: `auth list` lists only profiles that exist on disk. `auth status` without `--profile` shows only the active profile and points to `auth list` and `auth status --profile <name>`. `auth logout --all` revokes (best-effort) and deletes local tokens for every signed-in profile and is mutually exclusive with `--profile`. `auth remove --profile <name>` revokes and deletes any profile (including `default` and its `state/`), switching the active profile to the first remaining profile or clearing `config.json` when none remain.

### Option order

`--help` lists a command's options in the order the command adds them; System.CommandLine doesn't sort them. It moves its built-in `-?, -h, --help` (and `--version` on the root) after them, then adds the options every command inherits from the root: `-h` and `--verbose`.

The order follows the task, not the alphabet. POSIX lists options alphabetically unless that makes the description more confusing, but [clig.dev](https://clig.dev/#help) recommends showing the most common options first, and `dotnet` doesn't sort its options either. Each command adds its options in this order:

1. Positional arguments: what the command acts on. Help shows them in their own section.
2. Main options, in the order you decide them.
3. Detail options that most runs leave unset.
4. Run controls, such as `--no-input`, `--yes`, `--dry-run`, and `--force`.
5. Overrides of the setup, such as `--client-secret`.
6. Common options, added automatically: `-h` and `--verbose`.

In `upload`, the main options are the video and the metadata file, then the fields in the metadata file's order: details, attachments, and visibility. The status declarations, such as `--made-for-kids`, are the detail options, followed by run controls, `--profile`, and `--client-secret`. Commands are listed in the order you use them: `auth`, `defaults`, `upload`, `update`, then the `validate` and `schema` helpers. Group headings like `git`'s would need a custom help renderer, because System.CommandLine 3.0 keeps its `HelpBuilder` internal.

### `upload` options

See [Usage](usage.md#upload-options) for the full option table and JSON field mapping.

`--video` (`-v`) is an option rather than a positional argument so every value has a name that matches its JSON field, and a value given to `--tags` or `--caption` is never taken for the video.

### Exit codes

See [Usage](usage.md#exit-codes) for the exit code table.

### Cancellation

Ctrl+C or SIGTERM cancels the running command: prompts, the wait for the description editor, the browser sign-in wait, and API calls all take the same cancellation token. The command then stops without an error message and exits with code 130. It shows the cursor again (selection prompts hide it) and ends the prompt's line. If the upload has started, it also prints a grey line saying that progress is saved and that running the same command again resumes. A second Ctrl+C within half a second counts as the same press; a later one ends the process at once, in case something doesn't respond to cancellation.

Cancelling the editor wait leaves the editor open. On Windows the editor runs in its own process group, so Ctrl+C doesn't reach it; otherwise, for a batch file editor such as `code.cmd` (`VISUAL=code --wait`), `cmd.exe` would stay behind and ask "Terminate batch job (Y/N)?".

`ConsoleCancellation` handles the signals with `PosixSignalRegistration`, and System.CommandLine's own handling is turned off (`ProcessTerminationTimeout = null`) because it throws an unhandled exception when a second signal arrives while the command is still running. Prompts use Spectre.Console's `PromptAsync`, because a synchronous prompt blocks its thread and can't be cancelled.

## Metadata

Example:

```json
{
  "$schema": "https://raw.githubusercontent.com/justinyoo/ytup/main/schemas/ytup.schema.json",
  "title": "Building AI apps with .NET",
  "tags": ["dotnet", "ai"],
  "thumbnail": "thumb.png",
  "captions": [{ "lang": "en", "file": "en.srt" }],
  "selfDeclaredMadeForKids": false,
  "publish": { "privacy": "public", "at": "2028-01-15T09:00:00+09:00" }
}
```

Other fields: `video`, `description`, `descriptionFile`, `category`, `language`, `localizations` (a map from BCP-47 language codes to `{ title, description | descriptionFile }`), `playlist`, `containsSyntheticMedia`, `embeddable`, `publicStatsViewable`, `license`, and `captions[].name`.

- Relative paths in a JSON file (`video`, `descriptionFile`, `localizations.<lang>.descriptionFile`, `thumbnail`, and `captions[].file`) resolve against the folder that contains the JSON file. Relative paths on the command line and in prompts resolve against the current directory.
- Unknown properties are errors, so a typo such as `titel` is caught instead of silently ignored. Duplicate `localizations` language keys (exact matches or keys that differ only in case) are rejected during parsing instead of silently overwriting earlier entries, and `null` localization entries are rejected too. `$schema`, comments, and trailing commas are allowed.
- The model is a C# record (`VideoMetadata`) deserialized with System.Text.Json source generation. The JSON Schema is generated from the same model with `System.Text.Json.Schema.JsonSchemaExporter`, then annotated with descriptions and YouTube limits. `schema` prints it, and the generated file is committed as [`schemas/ytup.schema.json`](../schemas/ytup.schema.json). A test fails if the committed file drifts from the model.
- [`samples/video.json`](../samples/video.json) is a complete example with a 10-second test video, English and Korean description files (`description.md`, `description-ko.md`), a Korean localization, a 1280×720 thumbnail, and English and Korean captions. It leaves out a schedule (a fixed date would expire). The video is ffmpeg's `testsrc2` pattern with a 440 Hz tone: `ffmpeg -f lavfi -i testsrc2=size=1280x720:rate=30 -f lavfi -i sine=frequency=440:sample_rate=48000 -t 10 -c:v libx264 -pix_fmt yuv420p -c:a aac -b:a 128k -movflags +faststart video.mp4`.

## Value precedence and prompts

Values are merged field by field: **CLI options > JSON metadata > interactive prompts > profile upload defaults > built-in defaults**. `description` and `descriptionFile` count as one field, so `--description` overrides a JSON or profile-default `descriptionFile`. `localizations` merges by language (case-insensitively) and, within the same language, merges `title` and `description`/`descriptionFile` field by field, so `--localized-title` can override a JSON entry's title while keeping its `descriptionFile`. `--caption` entries replace JSON entries with the same language and keep the others. The publish decision is taken as a whole from one source, so `--privacy` or `--publish-at` replaces the JSON or profile-default `publish` setting instead of mixing, for example, `--privacy private` with a JSON schedule.

Per-profile upload defaults live in `~/.ytup/profiles/<name>/profile.json` and are managed with `ytup defaults` (or `ytup defaults show`), `ytup defaults set`, and `ytup defaults clear`. They cover reusable channel-level fields (`description`, `descriptionFile`, `tags`, `category`, `language`, `playlist`, `privacy`, `selfDeclaredMadeForKids`, `containsSyntheticMedia`, `embeddable`, `publicStatsViewable`, `license`), validated before saving, and leave `VideoMetadata` / `schemas/ytup.schema.json` unchanged.

The tool prompts only when standard input and output are an interactive terminal and `--no-input` isn't set.

- **Guided mode**: if you pass no metadata (no `--meta` and no metadata options other than `--video`), the tool walks you through the file (unless `--video` gave it), title, description (opens your editor), tags, thumbnail, captions, optional localized titles and descriptions, and privacy or schedule. Optional prompts accept an empty answer. If you opt in to localizations, the tool asks for the default `language` (unless profile defaults already set it), then prompts for each language's code, title, and required description (written in your editor or read from a `.txt` or `.md` file). When the profile has upload defaults, declining the editor keeps the default description, opening the editor pre-fills it with the default description or description file as an editable template, leaving tags empty keeps the default tags, and the default privacy appears first in the visibility picker.
- Otherwise it prompts only for required values that are still missing: the video file, the title, and `language` when `localizations` is set (and no profile default supplies it).
- Without prompts, a missing required value is an error (exit code 2).

The description editor is `$VISUAL`, then `$EDITOR`, then Notepad on Windows (`nano`, then `vi`, elsewhere). The temporary file lives in the user's temp folder and is deleted afterwards. Editors start by absolute path from the temp folder: Notepad and `cmd.exe` (which runs a `$VISUAL` or `$EDITOR` command line) come from the system folder, `cmd.exe` runs with `NoDefaultCurrentDirectoryInExePath` so it doesn't look in the current folder, and `nano` or `vi` are found only in absolute `PATH` entries, so a planted `cmd.exe` or `notepad.exe` in a project folder never runs. If the editor returns within 2 seconds (it handed the file to an already open window, such as tabbed Notepad or VS Code without `--wait`), the tool waits for you to press Enter.

Built-in defaults: privacy `private`. Every other optional field is left unset unless given by CLI options, JSON metadata, prompts, or profile upload defaults, so YouTube applies its own defaults.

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
| `language` | BCP-47 shaped code, such as `ko` or `en-US`. Required when `localizations` is non-empty (error on `upload`, warning on `validate` because `--language` or profile defaults can supply it). |
| `localizations` | Map of unique BCP-47 language codes, each different from `language` (compared case-insensitively). Each entry requires `title` (1 to 100 characters, no `<` or `>`) and either `description` or `descriptionFile` (not both; 1 to 5,000 characters, not whitespace-only, no `<` or `>`, warning above 5,000 UTF-8 bytes). |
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
3. **Upload** with `videos.insert` as a resumable upload in 8 MB chunks, always with `privacyStatus: private`, with a progress bar (plain progress lines when output isn't a terminal). The request sends `part=snippet,status` by default, or `part=snippet,status,localizations` when `localizations` is non-empty, with no extra API call. Each chunk request may take up to 10 minutes, for slow connections.
4. **Thumbnail** with `thumbnails.set`.
5. **Captions** with `captions.insert`, one per track.
6. **Playlist** with `playlistItems.insert`.
7. **Publish**: for `public` or `unlisted`, read the current status with `videos.list` and send `videos.update` with the new privacy. For a schedule, send `private` plus `publishAt` (re-checking that the time is still in the future). For `private`, nothing is sent.
8. Print the watch URL and the YouTube Studio URL.

Any failure stops the run before the publish step, so the video stays private.

### Status fields

`videos.update` replaces the whole `status` part, and unspecified mutable fields would reset. The publish step therefore copies every mutable status field (`embeddable`, `license`, `publicStatsViewable`, `selfDeclaredMadeForKids`, `containsSyntheticMedia`) from the current status returned by `videos.list`, overriding only what you specified. On `videos.insert`, only fields you specified are sent; unset booleans stay absent instead of becoming `false`. `madeForKids` is read-only and never sent. `publishAt` is sent as RFC 3339 in UTC (`2028-01-15T00:00:00Z`), because the client library would otherwise format the offset as `+09`.

### Resume

Progress is saved after every step in a state file under the per-user app folder, not next to the video, because it can hold the resumable upload session URI, which works like a capability. The file is protected the same way as tokens. Progress is isolated per profile: the `default` profile keeps `state/` and the legacy SHA-256 hash of the video's canonical path, size, and last-write time (so existing saved progress resumes without migration); other profiles store state under `profiles/<name>/state/` with the profile name included in the hash, so the same video can be uploaded to multiple channels independently. Editing the video starts a new upload.

- If the upload session URI is saved but the upload didn't finish, the next run resumes that session. If the session has expired, it starts a new upload.
- Completed steps are skipped. The thumbnail step reruns if the thumbnail file changed; caption tracks are tracked by language and name; the publish step reruns if the requested privacy or schedule changed.
- When everything is done, the tool reports the existing video instead of uploading a duplicate. `--restart` ignores the saved progress and uploads the file as a new video; the saved progress is discarded only right before the upload starts, so `--restart --dry-run` or a declined confirmation keeps it. The earlier video stays on YouTube.
- `UploadState` also records the metadata last sent by `videos.insert` (and updated by the publish step or `ytup update`) as per-field hashes (`title`, `description`, `tags`, `localizations`) along with the applied `category`, `language`, status flags, and caption file fingerprints. When `ytup upload` runs for an already uploaded video and any of those fields differ from what was applied, it lists the unapplied fields in a warning and prints a `ytup update` command to apply them. Older state files without recorded metadata produce no false warning.

## Update flow

`ytup update` edits an uploaded video through a read-merge-write pipeline:

1. **Target resolution**: `ytup` accepts `--video-id` (bare 11-character ID, `youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/`, or YouTube Studio URL) or `--video <file>` (resolves the video ID from the selected profile's saved `UploadState`). When `--video-id` is given alongside a reused `--meta` file, the file's `video` field is ignored; when neither `--video-id` nor `--video` is passed on the command line, `ytup` falls back to `--meta`'s `video` field or prompts interactively for a video ID or URL.
2. **Precedence**: **CLI options > `--meta` JSON > current YouTube values** (or, when you pass no edits in an interactive terminal, **interactive field selection > current YouTube values**). Profile upload defaults (`ytup defaults`) are intentionally omitted during `update` so editing one field never overwrites existing video metadata.
3. **Read current state (least privilege)**: `ytup` connects with `youtube.readonly` (already satisfied by `youtube.force-ssl`) and calls `videos.list(part=snippet,status,localizations)`. When you pass no edits in an interactive terminal, it prints the video's current metadata and opens a `MultiSelectionPrompt` (`PromptAsync`) so you can pick only the fields to edit, pre-filling each selected field with its current YouTube value. `captions.list` (`youtube.force-ssl`) runs lazily only when at least one requested caption isn't skipped via saved fingerprints, and `playlistItems.list` (`youtube.readonly`) runs lazily only for playlists specified by `--playlist` or `--remove-playlist`.
4. **Merge and diff**:
   - **`snippet`**: Preserves `title`, `categoryId`, `description`, `tags`, `defaultLanguage`, and `defaultAudioLanguage`, preventing YouTube from resetting `defaultAudioLanguage` to `en-US`. To clear optional fields, pass `--clear-description` or `--clear-tags`, or set `"description": ""` or `"tags": []` in `--meta`.
   - **`status`**: Carries over every mutable field and always sends the current `privacyStatus`, so forced-private and members-only videos never fail with `403 forbiddenPrivacySetting`. Passing `--privacy` without `--publish-at` cancels an existing schedule; omitting visibility options preserves it.
   - **`localizations`**: Merges by language (case-insensitively) onto YouTube's existing localizations, so a title-only or description-only edit keeps the other field and leaves other languages untouched. `--remove-localization <lang>` deletes individual languages; to remove the last non-default localization, `ytup` sends a map containing only the default language entry, because YouTube ignores an empty `{}` map.
   - **Minimal parts**: Sends only the parts that changed, combined into a single `videos.update` call (50 units total). If nothing differs, `ytup` exits cleanly without calling `videos.update`.
   - **Thumbnail, captions, and playlists**: Reused `--meta` thumbnails and captions whose fingerprints match the local `UploadState` are skipped automatically, while CLI `--thumbnail`/`--caption` flags and `--force-thumbnail` always run. Non-ASR caption tracks matching `(language, name)` are replaced with `captions.update` (enforcing YouTube's 20 MiB limit; automatic `ASR` tracks are ignored and never replaced), and unmatched tracks are added with `captions.insert`. Playlists check current membership via `playlistItems.list` first, skipping duplicates on add and deleting matched items on `--remove-playlist`.
5. **Summary, `--dry-run`, confirmation, and write**: `ytup` prints a before/after diff table, a read + write quota estimate, and the permissions status. `--dry-run` stops after reading (`youtube.readonly`, plus `youtube.force-ssl` only when captions are inspected). Before writing, `ytup` requests additional scopes only when the planned write steps need permissions beyond the read phase (thumbnail-only updates need `youtube.upload`; metadata, caption, and playlist writes need `youtube.force-ssl`). After each step, any matching local `UploadState` is updated to stay in sync.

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

- By default, `auth login` requests `https://www.googleapis.com/auth/youtube.force-ssl` together with OIDC account identity scopes (`openid` and `https://www.googleapis.com/auth/userinfo.email`). That single YouTube scope covers uploading videos, setting thumbnails, reading channel details (`channels.list`, 1 quota unit), adding captions and playlists, and publishing or scheduling—so most users sign in once per profile without a redundant `youtube.readonly` checkbox. Account email is parsed locally from `id_token` without an extra network call.
- Users who want narrower permissions for private uploads and thumbnails can opt in with `auth login --upload-only`, which requests `https://www.googleapis.com/auth/youtube.upload` plus read-only account and channel identification (`https://www.googleapis.com/auth/youtube.readonly`, `openid`, `email`).
- `upload` tracks per-step scope requirements (`youtube.upload` for `videos.insert` and `thumbnails.set`; `youtube.force-ssl` for captions, playlists, and publishing or scheduling) and treats `youtube.force-ssl` as satisfying both `youtube.upload` and `youtube.readonly`. Existing `--upload-only` and legacy `youtube.upload`-only tokens keep working for private uploads without re-login, escalate incrementally when a run needs `youtube.force-ssl`, and opportunistically record `snippet.channelId` and `snippet.channelTitle` from `videos.insert`.
- The tool never requests the `youtube` or `youtubepartner` scopes.
- Google's consent screen lets you untick scopes, so after sign-in the tool checks the required scopes and fails clearly if a needed one is missing (optional identity scopes degrade gracefully with a warning).
- In `--no-input` mode the tool never opens a browser; it fails with exit code 3 and tells you to run `auth login`.

### Token and state storage

- Everything lives in one per-user app folder, `.ytup` in the home directory, on every platform: `%USERPROFILE%/.ytup` on Windows and `$HOME/.ytup` on macOS and Linux. One location means the same setup instructions and scripts everywhere, so the tool deliberately doesn't use `%APPDATA%` or `XDG_CONFIG_HOME`. On Windows the folder inherits the profile's ACL (the user, SYSTEM, and Administrators). `YTUP_HOME` (an absolute path) overrides the location.
- Tokens are stored through a custom `IDataStore` in `tokens/`, keyed by normalized profile name (`default` for existing sign-ins without migration), encrypted with DPAPI (`CurrentUser`, with app-specific entropy) on Windows, and written with mode `0600` in a `0700` folder elsewhere. Writes are atomic (temporary file, then rename). Nothing is written to the current directory, and the library's default `FileDataStore` is never used. `auth logout` deletes only the target profile's token (and clears its cached account/channel identity while preserving upload defaults); `auth logout --all` revokes (best-effort) and deletes every signed-in profile's token.
- Active profile selection lives in `~/.ytup/config.json`, and per-profile cached identity (`accountEmail`, `channelId`, `channelTitle`, `channelHandle`) and upload defaults live in `~/.ytup/profiles/<name>/profile.json`, both written atomically with mode `0600` in `0700` directories on Unix. Reads never create files or folders, preserving `--dry-run` and `auth status` zero-write guarantees.
- The default shared `client_secret.json` location is `~/.ytup/client_secret.json`, with optional per-profile overrides at `~/.ytup/profiles/<name>/client_secret.json`. Resolution order is `--client-secret` > `YTUP_CLIENT_SECRET` > profile file > shared file.
- `auth init` installs the shared client secret (or a per-profile client with `--profile <name>`). It reads the downloaded file once (at most 64 KB), checks that it's a Desktop app client, and writes the same bytes atomically (a new `0600` temporary file, then a rename). Without a file argument, it offers the newest `client_secret*.json` in the Downloads folder: the Downloads known folder on Windows, which follows OneDrive or a moved folder, and `XDG_DOWNLOAD_DIR` or `~/Downloads` elsewhere.
  - The file stays plain JSON, because Google's client library reads it and a Desktop app's client secret isn't confidential. On Windows it relies on the profile's ACL.
  - On macOS and Linux, `auth init` removes group and other access from the file, any profile folders, and the app folder. It always tightens `~/.ytup`, but a `YTUP_HOME` folder only when it holds nothing but ytup's own entries (`client_secret.json`, `config.json`, `profiles`, `tokens`, `state`, `.DS_Store`), since that variable could point to a shared folder; otherwise it warns.
  - Replacing a client with a different client ID needs confirmation or `--force`, and deletes only the local sign-ins that depended on that client (profiles with their own per-profile client keep their tokens when the shared client is replaced, and replacing a per-profile client deletes only that profile's token). A new secret for the same client ID keeps existing sign-ins.
  - `auth status` reports group or other access to the active/selected profile's client secret file and, for an installed file, to the app and profile folders.
- The folder's location doesn't affect decryption (the DPAPI entropy comes from `AppName`, and file names don't depend on the folder), so moving the folder keeps sign-ins and saved progress.

### No secrets in output

- Tokens, authorization codes, and client secrets are never printed or logged, including with `--verbose`.
- The Google client library's logger stays at its default `NullLogger`, because the library logs the authorization code at debug level and the resumable upload session URI at error level. There is no HTTP request or response dumping.
- Parse failures of `client_secret.json` or the token store report a generic message and never include the parser's message, which could echo the value.
- All error output goes through a redactor that masks anything shaped like an access token, refresh token, authorization code, or client secret, as a last line of defense.

### Input files

Every file input (video, thumbnail, captions, description file, metadata file) is opened through an input file guard:

- A per-type **extension allowlist**, checked on the path you gave and on the resolved final path. There is no denylist.
- The guard opens the file, then identifies the **actually opened file**: on Windows with `GetFinalPathNameByHandleW` and the volume serial number plus 128-bit file ID (`GetFileInformationByHandleEx` with `FileIdInfo`, which also works on ReFS and Dev Drive); on Linux through `/proc/self/fd`; elsewhere by resolving symbolic links. It refuses the file if it is the client secret file or any file in the app folder (config, profiles, tokens, and state). Comparing the opened file defeats trailing dots or spaces, 8.3 short names (`YOUTUB~1.JSO`), symbolic links, and junctions, and on Windows also hard links (the file ID matches).
- The same open handle is used for the upload (read sharing only), so the checked file is the uploaded file. Thumbnails must also carry a JPEG or PNG signature, and the upload step refuses a video whose size or last-write time changed since validation.

### Supply chain

- Central Package Management (`Directory.Packages.props`) with NuGet lock files; CI restores in locked mode.
- `nuget.config` uses only nuget.org, with package source mapping.
- NuGet Audit covers direct and transitive packages; CI treats warnings, including vulnerable-package warnings, as errors.
- Dependabot updates NuGet packages (in one grouped pull request a week), the .NET SDK, and GitHub Actions. For the .NET SDK it opens pull requests only for new major versions, because `global.json` already rolls forward to the newest installed feature band and patch. Dependabot doesn't regenerate the lock files of projects that reference the updated project ([dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950)), so before merging a NuGet update, run `dotnet restore --force-evaluate` on its branch and push the changed lock files.
- Every GitHub Action is pinned to a full commit SHA, and workflows declare least-privilege `permissions`.
- Versions are derived from `v*` Git tags with `MinVer` (`Directory.Build.props`). `MinVer` runs at compile and pack time, not restore time, so `packages.lock.json` stays stable across commits and tags. Both registries ship dedicated READMEs (`src/YouTubeUpload.Cli/README.md` for nuget.org and `npm/ytup/README.md` for npmjs.com, with absolute GitHub URLs checked by `PackageReadmeTests`), and NuGet includes a `128x128` PNG package icon (`src/YouTubeUpload.Cli/icon.png` rendered from `assets/icon.svg`, checked by `PackageIconTests`).
- Packaging uses .NET 10+ RID-specific `.NET tool` packages (`RuntimeIdentifiers` in `src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj`): six self-contained, compressed single-file executables (`win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`), a framework-dependent `any` fallback (with `RollForward=Major`), and the top-level pointer package `ytup`. Because self-contained RID packages place binaries under `tools/any/<rid>/`, users on the .NET 10 SDK (LTS) can install and run `ytup` (including via `dnx`) without installing the .NET 11 runtime. Trimming and Native AOT are intentionally left off for now because `Google.Apis.YouTube.v3` serializes with `Newtonsoft.Json` reflection and produces `IL2104`/`IL3053` warnings under `TreatWarningsAsErrors`.
- npm distribution (`npm/`) reuses the same six self-contained RID executables by extracting them from the packed `.nupkg` archives (`npm/scripts/pack.mjs`). It produces six scoped platform packages (`@ytup/win32-x64`, `@ytup/win32-arm64`, `@ytup/darwin-arm64`, `@ytup/darwin-x64`, `@ytup/linux-x64`, `@ytup/linux-arm64`) plus the main `@ytup/cli` package, which exposes the `ytup` command via `bin`, requires `engines.node: ">=22"`, has zero runtime npm dependencies and no `postinstall` script, and pins all six platform packages to the exact release version in `optionalDependencies`. The main package is scoped as `@ytup/cli` because npm's server-side typosquatting filter blocks unscoped `ytup` as too similar to existing short packages (`yup`, `tsup`, etc.). Linux platform packages declare `"libc": ["glibc"]` so Alpine (musl) hosts skip incompatible binaries and receive a clear fallback message. The Node.js launcher (`npm/ytup/bin/ytup.js`) spawns the binary with `stdio: 'inherit'`, preserves exit codes (`0`, `1`, `2`, `3`, `130`), ignores `SIGINT` while waiting for `ytup`'s `ConsoleCancellation` shutdown, and forwards `SIGTERM`. `NpmPackageTests` enforces parity across `npm/ytup/lib/platforms.json`, `npm/ytup/package.json`, and `YouTubeUpload.Cli.csproj`.
- CI (`.github/workflows/ci.yml`) and releases (`.github/workflows/release.yml`) share `.github/workflows/_build-and-verify.yml` (`workflow_call`), which runs .NET and Node.js 22 launcher unit tests across Windows, macOS, and Ubuntu, then packs all eight `.nupkg` files and all seven npm `.tgz` tarballs. Two 3-OS smoke-test matrices verify the packed artifacts with `DOTNET_ROOT` invalidated (including Apple Silicon ad-hoc Mach-O signing): `smoke-test` installs the NuGet packages via `packageSourceMapping`, and `smoke-test-npm` installs `@ytup/cli` on Node.js 22 from an isolated offline HTTP registry (`npm/scripts/smoke-registry.mjs`), confirming that only the host platform package is installed and that `--help`, `--version`, `schema` diff, `validate`, `upload --dry-run`, exit code `2`, and `--omit=optional` error handling all behave as expected. On pushes to `main` in a public repository, `ci.yml` runs a separate `attest` job to generate build provenance for all `*.nupkg` and `*.tgz` artifacts with `actions/attest-build-provenance`.
- Releases (`.github/workflows/release.yml`) run on `v*` tags. The workflow invokes `_build-and-verify.yml` with `verify-tag: true` to verify that the tag matches the `MinVer`-derived version while running the same 3-OS build, pack, and smoke-test matrices; attests build provenance (`actions/attest-build-provenance`); and pauses for manual approval in the `release` GitHub environment. After approval, two parallel jobs publish via keyless **Trusted Publishing** (`id-token: write`, with no long-lived tokens): `publish-nuget` uses `NuGet/login` to push RID and `any` sub-packages with `--skip-duplicate` before the strict top-level pointer, and `publish-npm` runs `npm/scripts/publish.mjs` on Node.js 24 (`npm >= 11.5.1`) to route prereleases to `--tag next` and push `@ytup/*` platform packages (skipping already-published versions) before strict `@ytup/cli`, with automatic npm Sigstore provenance. Finally, a separate `github-release` job (`contents: write`) builds structured release notes (`.github/scripts/release-notes.mjs`, combining install commands, `.github/release.yml`-categorized PR notes, first-parent commit history, provenance verification, and `.nupkg` SHA-256 checksums) and creates the GitHub Release with all `.nupkg` files attached.

## Architecture

```mermaid
flowchart TB
    subgraph Cli[YouTubeUpload.Cli - dotnet tool]
        Cmd[System.CommandLine commands]
        Ui[Spectre.Console prompts, tables, progress]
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

- `src/YouTubeUpload.Core`: the metadata model and its JSON context and schema, video and playlist reference parsing, merging and validation, profile naming/config/defaults storage, the upload and update planners and orchestrators, the `IYouTubeClient` abstraction and its Google implementation, OAuth, and the security primitives.
- `src/YouTubeUpload.Cli`: commands, prompts, rendering, and packaging as the dotnet tool.
- `tests/YouTubeUpload.Tests`: xUnit v3 tests on Microsoft.Testing.Platform. The orchestrator is tested against a fake `IYouTubeClient`; no test signs in or calls YouTube.

The tool's name, `ytup`, is defined once, as `AppName` in `Directory.Build.props`, and reaches the code as assembly metadata that `AppInfo` reads. It sets:

- the package ID, `ToolCommandName`, and the CLI's assembly name, so `dotnet build` produces `ytup.exe` and `ytup.dll`;
- the name in the help's usage line and the command in hints such as "Run 'ytup auth login'";
- the settings folder `~/.ytup` and the environment variable prefix (`YTUP_HOME`, `YTUP_CLIENT_SECRET`, `YTUP_PROFILE`);
- the schema file name (`ytup.schema.json`), the DPAPI entropy, and the API client's application name.

`ytup` wasn't taken on NuGet, PyPI, crates.io, or Homebrew in December 2026; on npm, the server-side similarity filter blocks unscoped `ytup`, so the npm package is published as `@ytup/cli` while still exposing the `ytup` command. Changing `AppName` moves the settings folder and changes the DPAPI entropy, so existing sign-ins and saved progress become unreadable.

## YouTube API notes

| Call | Scope used | Quota |
|---|---|---|
| `channels.list` | `youtube.readonly` or `youtube.force-ssl` | 1 unit (run once at sign-in to cache channel title and handle) |
| `videos.insert` | `youtube.upload` or `youtube.force-ssl` | Own bucket since June 2026: 100 calls a day by default |
| `videos.list` | `youtube.readonly` or `youtube.force-ssl` | 1 unit |
| `videos.update` | `youtube.force-ssl` | 50 units |
| `thumbnails.set` | `youtube.upload` or `youtube.force-ssl` | 50 units |
| `captions.list` | `youtube.force-ssl` | 50 units |
| `captions.insert` | `youtube.force-ssl` | 400 units |
| `captions.update` | `youtube.force-ssl` | 450 units |
| `playlistItems.list` | `youtube.readonly` or `youtube.force-ssl` | 1 unit |
| `playlistItems.insert` | `youtube.force-ssl` | 50 units |
| `playlistItems.delete` | `youtube.force-ssl` | 50 units |

Other methods share 10,000 units a day. The summary shows the estimate for the steps that will run.

- `status.publishAt` is valid only with `privacyStatus: private` and must be in the future.
- Updating `snippet.title` is blocked (`UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE`) while a Title Test & Compare experiment is active in YouTube Studio; `ytup` translates this error with an actionable hint.
- Custom thumbnails require a verified channel; the tool reports YouTube's error with that hint. Since September 14, 2026 they can be up to 50 MB, except 2 MB for videos in the Movies category.
- `captions.update` enforces a 20 MiB media limit (larger files up to 100 MiB fail with HTTP 503) and rejects automatic speech recognition (`ASR`) tracks with HTTP 403.
- The description limit is unsettled. The Data API reference gave it as 5,000 bytes (the revision history entry that introduced the limits, and the reference as of November 2026); the current reference, last updated December 3, 2026, says 5,000 characters, as YouTube Help does, and the revision history records no behavior change. The tool therefore errors above 5,000 characters and only warns above 5,000 UTF-8 bytes, and an `invalidDescription` error suggests shortening the description to 5,000 bytes. A live upload of a long Korean description settles which unit applies.
- YouTube checks the 500-character tag limit before filtering, then silently drops tags longer than 100 characters, single-character ASCII or Latin-1 tags, and duplicates. The tool warns about them.
- End screens, cards, dubbed (multi-language) audio tracks, and per-language thumbnails can't be set through the public YouTube Data API v3 (checked against discovery revision `20261218`); dubbed audio and per-language thumbnails are available only in desktop YouTube Studio.
- With the OAuth consent screen in **Testing** status, refresh tokens expire after 7 days. The tool detects `invalid_grant` and asks you to sign in again.

### Machine-readable `--json` and scoped `--dry-run`

- **Scoped `--dry-run`**: `--dry-run` is intentionally scoped to mutating commands (`upload`, `update`, `auth init`, `auth logout`, `auth remove`, `defaults set`, and `defaults clear`), and intentionally omitted from read-only commands (`auth status`, `auth list`, `defaults show`, `validate`, `schema`). Non-mutating inspection helpers in `YouTubeUpload.Core` (`PrivateFile.PreviewRemoveGroupAndOtherAccess`, `ClientSecretsInstaller.InspectPermissions`, `ClientSecretsInstaller.PreviewInvalidatedSignIns`, `ProfileStore.PreviewDeleteProfile`, `ProtectedTokenDataStore.CountAll`/`CountOrphans`) ensure dry-run previews and live mutations share the same rules without writing to `~/.ytup` or contacting Google.
- **Machine-readable `--json`**: Every command except `schema` (which already emits raw JSON Schema) supports `--json`. DTO models (`src/YouTubeUpload.Cli/Json/CliJsonModels.cs`) are serialized via a source-generated `JsonSerializerContext` (`CliJsonContext`) directly to raw `CliEnvironment.Output` (stdout), keeping Spectre tables, prompts, and progress bars off stdout. When `--json` is passed, parse errors and exceptions caught in `CliApplication` emit a redacted `CliJsonErrorResponse` envelope (`command`, `ok: false`, `exitCode`, `error`, optional `hint`/`videoId`/`step`/`issues`) while preserving exact exit codes (`0`, `1`, `2`, `3`, `130`). Tokens and client secrets are never included in JSON models.

### AI agent skills and multi-agent plugin distribution

- Four focused, job-to-be-done Agent Skills live under `skills/` (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`). Each directory is self-contained (`SKILL.md`, `README.md`, `plugin.json`, `references/`, `evals/<name>/eval.yaml`, `thumbnail.svg`, and a strictly validated 1024×1024 `thumbnail.png` derived from `assets/icon.svg`) so individual skill plugins work standalone and pass Vally's `valid-refs` policy.
- Cross-agent distribution manifests share the `ytup` identifier across GitHub Copilot CLI (`marketplace.json`, root `plugin.json`, per-skill `skills/*/plugin.json`), Claude Code (`.claude-plugin/`), Codex CLI and ChatGPT desktop (`.agents/plugins/marketplace.json`, `.codex-plugin/plugin.json`), Cursor (`.cursor-plugin/marketplace.json`), and Gemini CLI (`gemini-extension.json`), documented in [`docs/skills-installation-guide.md`](skills-installation-guide.md).
- `.github/workflows/skill-lint.yml` validates manifest parity, per-skill contracts, and version sync (`tests/skills/*.test.mjs`, including strict PNG chunk checks), runs static Vally specification and reference linting (`.github/scripts/lint-skills.mjs`), and runs `vally lint --eval-spec <spec> --strict` for each skill's `eval.yaml` using pinned tooling in `.github/tools/vally/` installed into `$RUNNER_TEMP/skills-validation` with `--ignore-scripts`. After stable `v*` releases publish, `.github/workflows/release.yml` runs `.github/scripts/sync-skill-versions.mjs` in its `sync-skill-versions` job to keep all plugin and marketplace manifests and `SKILL.md` `metadata.version` values aligned with the latest release tag on `main`.

## Testing

`dotnet test` (Microsoft.Testing.Platform, enabled in `global.json`) covers: JSON parsing and path resolution, precedence, every validation rule, schema drift, scope planning and satisfaction, the orchestrator order and resume behavior against a fake client, status field preservation, the protected token store, profile naming, case-preserving resolution, per-profile token and upload state isolation, account and channel caching, per-profile upload defaults, installing OAuth client files with `auth init` (owner-only permissions, the Downloads offer, and selective token replacement), the input file guard (trailing dots and spaces, 8.3 names, junctions, symbolic links, hard links, and profile files; tests skip what the platform or file system doesn't support), the OAuth `state` check and PKCE request shape, the redactor, and the CLI end to end with a fake YouTube connection, including `auth` profile management, `defaults`, guided prompts, options over JSON, exit codes, cancellation, and `--dry-run`. CI builds and runs the tests on Windows, macOS, and Ubuntu. Live sign-in and real uploads are left to a manual end-to-end test.
