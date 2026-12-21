# Usage

Complete command and metadata reference for `ytup`. For initial OAuth setup and revoking access, see [Google Cloud setup](google-cloud-setup.md). For architecture and design decisions, see [docs/design.md](design.md).

## Running without installing

With [Node.js 22 LTS](https://nodejs.org/) or later, run `ytup` directly from npm with `npx` on Windows, macOS, or glibc-based Linux (`x64`/`arm64`)—no .NET runtime is required:

```bash
npx @ytup/cli auth status
npx @ytup/cli --help
```

With the .NET 10 SDK or later, run `ytup` directly from nuget.org with `dnx` (self-contained packages are picked automatically on Windows, macOS, and Linux `x64`/`arm64`; other platforms use the framework-dependent fallback and need the .NET 11 runtime or later):

```bash
dnx ytup -- auth status
dnx ytup -- --help
```

Put `--` before `ytup` commands and flags so `dnx` does not intercept options such as `--help`, `--version`, or `-v`.

From a local clone of the repository, you can also run `ytup` through the SDK. Everything after `--` goes to `ytup`:

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

Or build once and run the executable:

```bash
# macOS and Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows (PowerShell)
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup.exe auth status
```

Where this documentation shows `ytup`, use whichever form you prefer. Every installation and execution method—including npm and the .NET tool—shares the `~/.ytup` settings folder, so sign-ins, profiles, defaults, and saved progress carry over. If both global tools are installed, `PATH` order determines which `ytup` runs.

## Commands

| Command | What it does |
|---|---|
| `ytup auth init [file] [--profile <name>] [--keep] [--force] [--no-input] [--dry-run] [--json]` | Installs the downloaded OAuth client file as `~/.ytup/client_secret.json` (or `~/.ytup/profiles/<name>/client_secret.json` with `--profile`), readable only by you, and deletes the download (`--keep` keeps it). Without a file, offers the newest `client_secret*.json` in your Downloads folder or fixes the permissions of an installed client. `--force` replaces a different installed client without asking and deletes affected local sign-ins; `--dry-run` previews without modifying files or tokens. |
| `ytup auth login [--profile <name>] [--switch] [--upload-only] [--force] [--timeout <seconds>] [--json]` | Signs in with Google in your browser for a profile. Requests `youtube.force-ssl`, `openid`, and `email` by default; pass `--upload-only` for private uploads and thumbnails only. Prompts for a profile name on first sign-in (default: `default`), and uses `--switch` to activate the profile immediately. `--force` signs in again without asking, and `--timeout <seconds>` changes the 5-minute wait (10 to 3,600 seconds). See [Profiles and multiple accounts](#profiles-and-multiple-accounts). |
| `ytup auth switch --profile <name> [--json]` | Makes an existing profile the active one. |
| `ytup auth list [--json]` | Lists existing profiles, marks the active one (`*`), and shows sign-in status, Google account, YouTube channel, OAuth client source, and configured defaults. |
| `ytup auth status [--profile <name>] [--json]` | Shows the active (or specified) profile's client secret file, permissions warning, sign-in status, Google account, YouTube channel, granted permissions, and upload defaults summary. Token values are never shown. |
| `ytup auth logout [--profile <name> \| --all] [--no-revoke] [--dry-run] [--json]` | Revokes access at Google and deletes the local token for one profile, or for all signed-in profiles with `--all`. `--no-revoke` only deletes local tokens; `--dry-run` previews without revoking or deleting. Keeps upload defaults and OAuth client files. |
| `ytup auth remove --profile <name> [--force] [--no-revoke] [--no-input] [--dry-run] [--json]` | Removes any profile (including `default`): revokes and deletes its token and deletes its local folder (upload defaults, saved progress, and any per-profile OAuth client). If the removed profile was active, switches to the first remaining profile or clears the active selection. `--dry-run` previews what would be removed without revoking or deleting. |
| `ytup defaults [show] [--profile <name>] [--json]` | Shows the upload defaults configured for the active or specified profile. |
| `ytup defaults set [--profile <name>] [options] [--dry-run] [--json]` | Sets or updates upload defaults for a profile (validated before saving). Omitted fields keep their existing values; `--dry-run` validates and previews without saving. |
| `ytup defaults clear [--profile <name>] [--all \| <fields>] [--dry-run] [--json]` | Clears all (`--all`) or selected upload defaults for a profile; `--dry-run` previews without modifying the profile. |
| `ytup upload [options]` | Validates, shows a summary (with profile, account, and channel), uploads as private, adds the thumbnail, captions, and playlist, then publishes or schedules. See [`upload` options](#upload-options). |
| `ytup update [options]` | Reads current values from YouTube, shows a before/after diff and quota estimate, and edits metadata, localizations, thumbnail, captions, playlists, or visibility on an uploaded video. See [Updating uploaded videos](#updating-uploaded-videos). |
| `ytup validate <meta.json> [--json]` | Checks a metadata file against the schema and YouTube's limits without uploading. |
| `ytup schema [--output <file>]` | Prints the JSON Schema for metadata files, or writes it to a file (`-o` is short for `--output`). |

Every command takes `--help` (`-h`, `-?`) and `--verbose`, and `ytup --version` prints the version. All commands except `schema` also accept `--json` for machine-readable output (see [Scripts and automation](#scripts-and-automation)). `auth login`, `auth status`, `auth logout`, `auth remove`, `upload`, `update`, and `validate` also take `--client-secret <path>` (or set `YTUP_CLIENT_SECRET`). Profile-aware commands take `--profile <name>` (or set `YTUP_PROFILE`). Set `YTUP_HOME` to an absolute path to move the settings folder from `~/.ytup`.

Help lists each command's options in task order rather than alphabetically: the main options first, then details and run controls such as `--no-input`, and `--client-secret` last.

## Profiles and multiple accounts

A **profile** is a named sign-in representing one Google account and one YouTube channel (including Brand Account channels). An existing single-account sign-in is automatically the `default` profile without any migration.

### Naming rules

Profile names use **kebab-case** with **case-insensitive matching** and **case-preserving display**:

- Allowed characters: ASCII letters (`a`–`z`, `A`–`Z`), digits (`0`–`9`), and single hyphens (`-`).
- Leading digits are allowed (for example `2nd-channel`, `work`, `matdaAIga`, `team-2026`).
- Matching ignores case (`--profile matdaaiga` finds `matdaAIga`), while the original casing you entered is preserved when displaying the profile name (`default` is always lowercase).
- `default` is simply the suggested name for the first profile (and automatically detected for existing pre-profile sign-ins); it can be removed just like any other profile.
- Leading/trailing hyphens (`-work`, `work-`), consecutive hyphens (`work--2`), spaces, path characters, names longer than 64 characters, and reserved OS device names (`con`, `nul`, `com1`, etc.) are rejected.

### Choosing a profile

Profile resolution follows this order:

1. `--profile <name>` on the command line
2. `YTUP_PROFILE` environment variable
3. Active profile saved by `ytup auth switch --profile <name>` (set automatically on your first `ytup auth login`, or `default` when an existing legacy sign-in is present)

Interactive `ytup auth login` behavior:

- **First sign-in (no profiles yet)**: prompts for a profile name (default: `default`) and makes it active.
- **Active profile expired or signed out**: signs the active profile back in directly.
- **Active profile already signed in** (without `--profile` or `--force`): offers to cancel, add a new profile (suggesting `default`, `default-1`, …), or re-sign in. With `--profile`, asks `[y/N] (N)` before re-signing in.
- **Signing into a non-active profile**: pass `--switch` to activate it immediately; otherwise, an interactive terminal asks `Switch active profile to '<name>'? [y/N] (N)`.

```bash
# First sign-in: asks for a profile name (default: 'default') and makes it active
ytup auth login

# Sign in a second account or Brand Account channel (add --switch to make it active immediately)
ytup auth login --profile work --switch

# Switch the active profile later (must already exist)
ytup auth switch --profile work

# Inspect all profiles or a specific profile
ytup auth list
ytup auth status                  # shows the active profile only, with hints for others
ytup auth status --profile work

# One-off upload to another profile without switching
ytup upload --profile work --video demo.mp4 --title "Work demo"

# Sign out one profile, or every signed-in profile at once (keeps defaults and client files)
ytup auth logout --profile work
ytup auth logout --all

# Permanently remove any profile (token, defaults, state, and any per-profile client)
ytup auth remove --profile work
```

Upload progress is isolated per profile, so you can upload the same video file to multiple channels without the second channel reporting "Nothing to do". To configure a separate OAuth client for one profile, see [Optional per-profile OAuth client](google-cloud-setup.md#optional-per-profile-oauth-client).

## Profile upload defaults

Each profile can store its own reusable upload defaults so switching profiles automatically carries over channel-level settings:

```bash
# Configure defaults for the 'work' profile
ytup defaults set --profile work \
  --category "Science & Technology" \
  --language ko \
  --tags dotnet ai \
  --playlist "PL..." \
  --privacy unlisted \
  --made-for-kids false \
  --description-file ./channel-footer.md

# View defaults for the active or named profile ('show' is optional)
ytup defaults
ytup defaults show --profile work

# Clear individual fields or every default
ytup defaults clear --profile work --description --tags
ytup defaults clear --profile work --all
```

- Supported fields: `--description` (`-d`), `--description-file` (stored as an absolute path), `--tags`, `--category`, `--language`, `--playlist`, `--privacy` (`private`, `unlisted`, `public`), `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, and `--license`. Per-video fields (`--video`, `--title`, `--localized-title`, `--localized-description`, `--localized-description-file`, `--thumbnail`, `--caption`, `--publish-at`) are intentionally excluded.
- `defaults set` merges incrementally with existing defaults and validates every field before saving. Setting `--description` replaces any saved `--description-file`, and vice versa.
- During `ytup upload`, CLI options and `--meta` values overwrite profile defaults field by field (including `description` and `tags`). In interactive guided mode (`ytup upload`):
  - Declining the description editor keeps the default description; opening the editor pre-fills it with the default description or description file so you can edit it as a template.
  - Leaving tags empty keeps the default tags.
  - The default privacy appears first in the visibility picker.
- Defaults are kept when you run `ytup auth logout` or `ytup auth logout --all`.

## Interactive mode

```bash
ytup upload
```

With no metadata, `ytup` asks for the video file, title, description, tags, thumbnail, captions, optional localized titles and descriptions, and privacy or schedule. If you give only the video (`ytup upload --video demo.mp4`), it skips the file question and asks for the rest. The description opens in `$VISUAL` or `$EDITOR`, or else in Notepad on Windows and in `nano` or `vi` elsewhere. If you add localizations, `ytup` asks for the default language (unless profile defaults already set it), then asks for each language's code, title, and required description (written in your editor or read from a `.txt` or `.md` file). `ytup` then shows a summary of every value and step and asks for confirmation. If your editor returns right away (for example VS Code without `--wait`, or Notepad opening the file as a tab in an existing window), `ytup` waits until you press Enter.

## Command-line options

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --tags dotnet ai \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-description-file ko=description-ko.md \
  --thumbnail thumb.png \
  --caption en=en.srt ko=ko.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2028-01-15T09:00:00+09:00
```

- In PowerShell, end each line with a backtick (`` ` ``) instead of `\`, or put the command on one line.
- `-v` is short for `--video`.
- `--tags`, `--caption`, `--localized-title`, `--localized-description`, and `--localized-description-file` take several values separated by spaces, or you can repeat them. Tags can also be separated by commas; quote any value that contains a space.
- Replace `PL...` with your playlist's ID or URL.
- `--publish-at` must be in the future. Without an offset, it's your local time.
- When you pass any metadata besides the video, `ytup` prompts only for required values that are still missing: the video file, the title, and `language` when `localizations` is set (unless profile defaults supply it).
- Run `ytup upload --help` for every option.

### `upload` options

| Option | JSON field | Notes |
|---|---|---|
| `--video, -v <file>` | `video` | Optional on the command line; can come from JSON or a prompt. |
| `--meta, -m <file>` | | JSON metadata file. Relative paths inside it resolve against its folder. |
| `--title, -t` | `title` | 1 to 100 characters, without `<` or `>`. |
| `--description, -d` | `description` | At most 5,000 characters, without `<` or `>`. |
| `--description-file <file>` | `descriptionFile` | Text (`.txt`, `.md`) file holding the description. |
| `--tags <tags>` | `tags` | Separated by commas or spaces; repeatable. Replaces the metadata file's tags. |
| `--category` | `category` | Category ID (`"28"`) or a well-known name (`"Science & Technology"`). |
| `--language` | `language` | BCP-47 code (such as `ko` or `en-US`). Sets both `snippet.defaultLanguage` and `snippet.defaultAudioLanguage`. Required when `localizations` is set. |
| `--localized-title <lang>=<title>` | `localizations.<lang>.title` | Several at once or repeated. 1 to 100 characters, without `<` or `>`. Merges with `--meta` by language. |
| `--localized-description <lang>=<text>` | `localizations.<lang>.description` | Several at once or repeated. 1 to 5,000 characters, without `<` or `>`. Merges with `--meta` by language; don't combine with `--localized-description-file` for the same language. |
| `--localized-description-file <lang>=<file>` | `localizations.<lang>.descriptionFile` | Several at once or repeated. Text (`.txt`, `.md`) file holding the localized description. Merges with `--meta` by language; don't combine with `--localized-description` for the same language. |
| `--thumbnail <file>` | `thumbnail` | `.jpg`, `.jpeg`, or `.png`, at most 50 MB (2 MB for videos in the Movies category). Requires a verified channel. |
| `--caption <lang>=<file>` | `captions[]` | Several at once (`en=en.srt ko=ko.vtt`) or repeated. Replaces the metadata file's track for the same language. |
| `--playlist` | `playlist` | Playlist ID or a playlist URL containing `list=`. |
| `--privacy` | `publish.privacy` | `private` (default), `unlisted`, or `public`. Uploads are always private until the last step. |
| `--publish-at <datetime>` | `publish.at` | ISO 8601 date and time, for example `2028-01-15T09:00:00+09:00` (local time if no offset). Schedules a public release. |
| `--made-for-kids <bool>` | `selfDeclaredMadeForKids` | `true` or `false`. Not sent unless set. |
| `--synthetic-media <bool>` | `containsSyntheticMedia` | AI disclosure (`true` or `false`). Not sent unless set. |
| `--embeddable <bool>` | `embeddable` | `true` or `false`. Not sent unless set. |
| `--public-stats-viewable <bool>` | `publicStatsViewable` | `true` or `false`. Not sent unless set. |
| `--license` | `license` | `youtube` or `creativeCommon`. Not sent unless set. |
| `--no-input` | | Never prompt. Missing required values are errors. |
| `--yes, -y` | | Skip the confirmation prompt. |
| `--dry-run` | | Validate and print the plan without signing in or uploading. |
| `--restart` | | Discard saved progress for this video file (for the selected profile) and start a new upload. |
| `--json` | | Write machine-readable JSON output to standard output. |
| `--profile <name>` | | Profile name (kebab-case). Defaults to `YTUP_PROFILE`, then the active profile (or `default` if none is configured). |
| `--client-secret <path>` | | Path to the Desktop app OAuth `client_secret.json`. Defaults to `YTUP_CLIENT_SECRET`, then `~/.ytup/profiles/<name>/client_secret.json`, then `~/.ytup/client_secret.json`. |

## JSON metadata

```json
{
  "$schema": "https://raw.githubusercontent.com/justinyoo/ytup/main/schemas/ytup.schema.json",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    }
  },
  "thumbnail": "thumb.png",
  "captions": [{ "lang": "en", "file": "en.srt" }],
  "playlist": "PL...",
  "selfDeclaredMadeForKids": false,
  "containsSyntheticMedia": false,
  "publish": { "privacy": "public", "at": "2028-01-15T09:00:00+09:00" }
}
```

```bash
ytup validate video.json                # optional: check without uploading
ytup upload --video demo.mp4 --meta video.json
```

- For offline editing or to match your exact installed version, generate a local copy with `ytup schema --output ytup.schema.json` and point `"$schema"` to `"./ytup.schema.json"`.
- Replace placeholders such as `PL...` with your own values.
- Relative paths in the JSON file resolve against the JSON file's folder (relative paths on the command line and in prompts resolve against the current directory). The video can also go in the file as `"video"`.
- Unknown properties are errors, so typos don't go unnoticed. Comments and trailing commas are allowed.
- `publish.privacy` is `private` (the default: the video stays private), `unlisted`, or `public`. `publish.at` schedules a public release; YouTube only schedules public releases.
- Values merge field by field in this order: **CLI options > JSON metadata > interactive prompts > profile upload defaults > built-in defaults (`private`)**. `description` and `descriptionFile` count as one field, `--caption` replaces the file's track for the same language, and `--privacy` or `--publish-at` replaces the whole `publish` setting. `localizations` merges by language (case-insensitively) and, within a language, merges `title` and `description`/`descriptionFile` field by field, so `--localized-title` can override a JSON entry's title while keeping its `descriptionFile`.
- Each entry under `localizations` is keyed by a unique BCP-47 language code that differs from `language` (compared case-insensitively). Every entry requires `title` and either `description` or `descriptionFile` (not both). Setting `localizations` requires `language` (from JSON, `--language`, or `ytup defaults set --language`); omitting `language` is a warning in `ytup validate` and an error in `ytup upload`.

A complete example, including a 10-second test video, is in [samples/](../samples/): `ytup upload --meta samples/video.json --dry-run`. Add `--video <your-video>` to try the same metadata with your own video.

## Updating uploaded videos

Edit an uploaded video's metadata, localizations, custom thumbnail, captions, playlists, or visibility from the terminal, without clicking through YouTube Studio:

```bash
# Edit a title and tags by video ID or URL (youtu.be, watch?v=, shorts/, live/, embed/, or Studio URL)
ytup update --video-id https://youtu.be/dQw4w9WgXcQ \
  --title "Updated title" \
  --tags dotnet ai

# Resolve the video ID from a file previously uploaded with ytup
ytup update --video demo.mp4 --description-file description.md

# Reuse an upload metadata file (ignores "video" when --video-id is set; skips unchanged thumbnail and captions)
ytup update --video-id dQw4w9WgXcQ --meta video.json

# Interactive field-selection editor: shows current YouTube values and prompts only for chosen fields
ytup update --video-id dQw4w9WgXcQ

# Preview the diff without writing anything (requires a sign-in with youtube.readonly or youtube.force-ssl)
ytup update --video-id dQw4w9WgXcQ --title "New title" --dry-run

# Update one localization's title (keeps its description and other languages) or remove a language
ytup update --video-id dQw4w9WgXcQ --localized-title "ko=수정된 한국어 제목"
ytup update --video-id dQw4w9WgXcQ --remove-localization ja

# Replace an existing caption track (or add a new one) and update playlist membership
ytup update --video-id dQw4w9WgXcQ --caption ko=ko-fixed.srt --playlist PLnew... --remove-playlist PLold...

# Clear optional fields or cancel a scheduled publish
ytup update --video-id dQw4w9WgXcQ --clear-description --clear-tags
ytup update --video-id dQw4w9WgXcQ --privacy private
```

Key behavior:

- **Only specified fields change**: `ytup update` reads the video's current metadata with `videos.list`, merges only the fields you specify, sends only the changed parts in a single `videos.update` call, and exits without writing if nothing differs.
- **Profile defaults aren't applied**: `ytup defaults` applies only to `ytup upload`, so editing one field never overwrites existing values with profile defaults.
- **Reusing `--meta` JSON**: When `--video-id` is set, the file's `video` property is ignored (even if that local file no longer exists); when neither `--video-id` nor `--video` is passed, `ytup` uses the file's `video` property to look up the saved video ID. Thumbnails and captions from `--meta` whose fingerprints match the saved upload state are skipped automatically; pass `--force-thumbnail`, or specify `--thumbnail` or `--caption` on the command line, to force re-uploading. Setting `"description": ""` or `"tags": []` in `--meta` clears those fields on update.
- **Localizations merge by language**: Updating an existing language's title keeps its description on YouTube (and vice versa) while leaving other languages intact. Adding a new language requires both a title and a description. `--remove-localization <lang>` removes a language, including clearing the last non-default localization.
- **Captions and playlists**: `--caption lang=file` replaces a matching uploaded caption track (automatic ASR tracks are never replaced) using `captions.update` (450 units, max 20 MiB), or adds a new track with `captions.insert` (400 units). `--playlist` adds the video to each playlist it isn't already in (50 units each); `--remove-playlist` removes it via `playlistItems.delete` (50 units each).
- **Least-privilege permissions**: `--dry-run` needs only `youtube.readonly` (plus `youtube.force-ssl` when captions are inspected); thumbnail-only updates need `youtube.readonly` and `youtube.upload`; metadata, caption, and playlist writes require `youtube.force-ssl`.

### `update` options

| Option | Notes |
|---|---|
| `--video-id <id-or-url>` | Bare 11-character YouTube video ID or URL (`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/`, or Studio URL). |
| `--video, -v <file>` | Local video file previously uploaded with `ytup` in the selected profile; resolves the video ID from saved progress. |
| `--meta, -m <file>` | JSON metadata file. Relative paths resolve against its folder. Options override its values. |
| `--title, -t` | New title: 1 to 100 characters, without `<` or `>`. |
| `--description, -d` | New description: at most 5,000 characters, without `<` or `>`. |
| `--description-file <file>` | Read the new description from a `.txt` or `.md` file. |
| `--clear-description` | Clear the existing description. |
| `--tags <tags>` | Replace tags (comma- or space-separated; repeatable). |
| `--clear-tags` | Clear all existing tags. |
| `--category` | Category ID or well-known name. |
| `--language` | Default BCP-47 language code (`snippet.defaultLanguage` and `snippet.defaultAudioLanguage`). |
| `--localized-title <lang>=<title>` | Merge a localized title by language; repeatable. |
| `--localized-description <lang>=<text>` | Merge a localized description by language; repeatable. |
| `--localized-description-file <lang>=<file>` | Read a localized description from a `.txt` or `.md` file; repeatable. |
| `--remove-localization <lang>` | Remove a localization by BCP-47 language code; repeatable. |
| `--thumbnail <file>` | Upload a new custom thumbnail (`.jpg`, `.jpeg`, or `.png`; at most 50 MB, or 2 MB for Movies). Requires a verified channel. |
| `--force-thumbnail` | Re-upload `--meta`'s thumbnail even when it matches the saved fingerprint. |
| `--caption <lang>=<file>` | Add a caption track or replace a matching non-ASR track for that language (at most 20 MiB when replacing); repeatable. |
| `--playlist <playlist>` | Add the video to one or more playlists (ID or URL; repeatable; skips if already present). |
| `--remove-playlist <playlist>` | Remove the video from one or more playlists (ID or URL; repeatable). |
| `--privacy` | `private`, `unlisted`, or `public`. Cancels an existing publish schedule unless `--publish-at` is also set. |
| `--publish-at <datetime>` | Schedule a future public release (ISO 8601; local time if no offset). |
| `--made-for-kids <bool>` | Declare whether the video is made for kids (`true` or `false`). |
| `--synthetic-media <bool>` | Disclose realistic altered or synthetic (AI-generated) content (`true` or `false`). |
| `--embeddable <bool>` | Whether other sites can embed the video (`true` or `false`). |
| `--public-stats-viewable <bool>` | Whether extended statistics are publicly viewable (`true` or `false`). |
| `--license` | `youtube` or `creativeCommon`. |
| `--no-input` | Never prompt. Requires a target video, at least one change, and `--yes` to apply. |
| `--yes, -y` | Skip the confirmation prompt. |
| `--dry-run` | Sign in to read current values and print the diff without writing anything. |
| `--json` | Write machine-readable JSON output to standard output. |
| `--profile <name>` | Profile name (kebab-case). Defaults to `YTUP_PROFILE`, then the active profile. |
| `--client-secret <path>` | Path to the Desktop app OAuth `client_secret.json`. |

## Scripts and automation

```bash
# Machine-readable inspection and dry-run previews
ytup auth status --json
ytup validate video.json --json
ytup upload --video demo.mp4 --meta video.json --dry-run --no-input --json
ytup update --video-id dQw4w9WgXcQ --title "Fixed title" --dry-run --no-input --json

# Non-interactive live execution
ytup upload --video demo.mp4 --meta video.json --no-input --yes --json
ytup update --video-id dQw4w9WgXcQ --title "Fixed title" --no-input --yes --json
```

- `--no-input` never prompts and never opens a browser: missing values and a missing sign-in are errors. Without a terminal (or with `--json`), `ytup` also refuses to upload or update unless you pass `--yes`.
- **Scoped `--dry-run`**: `--dry-run` is supported on every mutating command (`upload`, `update`, `auth init`, `auth logout`, `auth remove`, `defaults set`, and `defaults clear`) and rejected on read-only commands (`auth status`, `auth list`, `defaults show`, `validate`, `schema`). `upload --dry-run` and local `auth`/`defaults --dry-run` commands need no sign-in and write nothing; `update --dry-run` signs in with read permissions to fetch current values from YouTube and compute the diff.
- **Machine-readable `--json`**: writes a single indented JSON document to standard output (`command`, `ok`, optional `dryRun`, and command-specific fields), keeping standard output free of ANSI markup and progress tables. Errors, parse failures, and validation failures with `--json` emit a structured error object (`ok: false`, `exitCode`, `error`, optional `hint`/`videoId`/`step`/`issues`) with all sensitive values redacted. Token values and client secrets are never serialized.
- For AI coding agents (GitHub Copilot CLI, Claude Code, Codex, Cursor, Gemini CLI), see the [Skills installation guide](skills-installation-guide.md).

### Exit codes

| Exit code | Meaning |
|---|---|
| 0 | Success, including `--dry-run`, "already uploaded", and "nothing to change" |
| 1 | The upload, update, or API call failed, or you declined the confirmation |
| 2 | Invalid metadata or options, a missing required value, or a missing `--yes` or `--force` without prompts |
| 3 | Sign-in is required or failed |
| 130 | Cancelled with Ctrl+C |

## Resuming

Ctrl+C stops `ytup` at any prompt or step without an error message. If it doesn't stop, press Ctrl+C again to end it at once.

Progress is saved after every step. If a run fails or you press Ctrl+C, fix the problem and run the same command again: finished steps are skipped and an interrupted upload continues from where it stopped. If everything is already done, `ytup` says so instead of uploading a duplicate. `--restart` uploads the file as a new video (the earlier one stays on YouTube); the saved progress is discarded only when the new upload starts, so `--restart --dry-run` is safe to try.

If you re-run `ytup upload` for an already uploaded file after changing its `title`, `description`, `tags`, `category`, `language`, `localizations`, or status flags, `ytup` warns that those changes weren't applied and prints a `ytup update` command to apply them.

## Limits worth knowing

- Custom thumbnails need a [verified channel](https://www.youtube.com/verify) and can be up to 50 MB (2 MB for videos in the Movies category).
- Descriptions (including localized descriptions) can be up to 5,000 characters. YouTube's older API documentation said 5,000 bytes, so `ytup` warns when a description is over 5,000 bytes in UTF-8 (about 1,666 Korean characters). If YouTube rejects it, shorten it.
- YouTube silently drops tags longer than 100 characters, single-character ASCII or Latin-1 tags (such as `a`), and duplicates; `ytup` warns about them before uploading or updating.
- Replacing an existing caption track (`captions.update`) has a 20 MiB file size limit (new caption uploads allow up to 100 MiB) and can't replace automatic (ASR) caption tracks.
- `videos.insert` has its own quota of 100 calls a day by default; `localizations` goes in the same `videos.insert` call and uses no extra quota. Other calls share 10,000 units a day, and the summary shows the estimate (`videos.list` 1, `videos.update` 50, `thumbnails.set` 50, `captions.list` 50, `captions.insert` 400, `captions.update` 450, `playlistItems.list` 1, and `playlistItems.insert` or `playlistItems.delete` 50).
- End screens, cards, video file replacement, dubbed (multi-language) audio tracks, per-language thumbnails, and per-language tags can't be set through the public YouTube Data API v3; dubbed audio and per-language thumbnails must be uploaded in desktop YouTube Studio.
