# Commands and options

Complete CLI reference for every `ytup` command, option, environment variable, and exit code.

## Commands

| Command | What it does |
| --- | --- |
| `ytup auth init [file] [--profile <name>] [--keep] [--force] [--no-input] [--dry-run] [--json]` | Installs the downloaded OAuth client file as `~/.ytup/client_secret.json` (or `~/.ytup/profiles/<name>/client_secret.json` with `--profile`), readable only by you, and deletes the download (`--keep` keeps it). Without a file, offers the newest `client_secret*.json` in your Downloads folder or fixes permissions on an already-installed client. `--force` replaces a different installed client without asking and deletes affected local sign-ins; `--dry-run` previews without modifying files or tokens. |
| `ytup auth login [--profile <name>] [--switch] [--upload-only] [--force] [--timeout <seconds>] [--json] [--client-secret <path>]` | Signs in with Google in your browser for a profile. Requests `youtube.force-ssl`, `openid`, and `email` by default; pass `--upload-only` for private uploads and thumbnails only. Prompts for a profile name on first sign-in (default: `default`); `--switch` activates the profile immediately. `--force` signs in again without asking, and `--timeout <seconds>` changes the 5-minute wait (10 to 3,600 seconds). |
| `ytup auth switch --profile <name> [--json]` | Makes an existing profile the active one. |
| `ytup auth list [--json]` | Lists existing profiles, marks the active one (`*`), and shows sign-in status, Google account, YouTube channel, OAuth client source, and configured defaults. |
| `ytup auth status [--profile <name>] [--json] [--client-secret <path>]` | Shows the active (or specified) profile's client secret file, permissions warning, sign-in status, Google account, YouTube channel, granted permissions, and upload defaults summary. Token values are never shown. |
| `ytup auth logout [--profile <name> \| --all] [--no-revoke] [--dry-run] [--json] [--client-secret <path>]` | Revokes access at Google and deletes the local token for one profile, or for all signed-in profiles with `--all`. `--no-revoke` only deletes local tokens; `--dry-run` previews without revoking or deleting. Keeps upload defaults and OAuth client files. |
| `ytup auth remove --profile <name> [--force] [--no-revoke] [--no-input] [--dry-run] [--json] [--client-secret <path>]` | Removes any profile (including `default`): revokes and deletes its token and deletes its local folder (upload defaults, saved progress, and any per-profile OAuth client). If the removed profile was active, switches to the first remaining profile or clears the active selection. `--dry-run` previews without revoking or deleting. |
| `ytup defaults [show] [--profile <name>] [--json]` | Shows the upload defaults configured for the active or specified profile. |
| `ytup defaults set [--profile <name>] [default options] [--dry-run] [--json]` | Sets or updates upload defaults for a profile (validated before saving). Omitted fields keep their existing values; `--dry-run` validates and previews without saving. |
| `ytup defaults clear [--profile <name>] [--all \| <field flags>] [--dry-run] [--json]` | Clears all (`--all`) or selected upload defaults (`--description`, `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`) for a profile; `--dry-run` previews without modifying the profile. |
| `ytup upload [options]` | Validates, shows a summary (with profile, account, and channel), uploads as private, adds the thumbnail, captions, and playlist, then publishes or schedules. See [`upload` options](#upload-options). |
| `ytup update [options]` | Reads current values from YouTube, shows a before/after diff and quota estimate, and edits metadata, localizations, thumbnail, captions, playlists, or visibility on an uploaded video. See [`update` options](#update-options). |
| `ytup validate <meta.json> [--json] [--client-secret <path>]` | Checks a metadata file against the schema and YouTube's limits without uploading. |
| `ytup schema [--output <file>]` | Prints the JSON Schema for metadata files, or writes it to a file (`-o` is short for `--output`). |

## Common options and environment variables

- **Global flags**: every command accepts `--help` (`-h`, `-?`) and `--verbose`, and `ytup --version` prints the version.
- **`--json`**: accepted by every command except `schema` (which already prints JSON Schema). See [Scripts and automation](../guides/automation.md#machine-readable---json).
- **`--dry-run`**: scoped to mutating commands that preview file, state, or API changes: `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`, `upload`, and `update`. Read-only commands (`auth status`, `auth list`, `defaults show`, `validate`, `schema`), `auth login`, and `auth switch` do not take `--dry-run`.
- **`--no-input`**: accepted by `auth init`, `auth remove`, `upload`, and `update`.
- **`--profile <name>`**: accepted by all profile-aware commands (`auth init`, `auth login`, `auth switch`, `auth status`, `auth logout`, `auth remove`, `defaults [show|set|clear]`, `upload`, `update`); required on `auth switch` and `auth remove`.
- **`--client-secret <path>`**: accepted by `auth login`, `auth status`, `auth logout`, `auth remove`, `upload`, `update`, and `validate` (used by `InputFileGuard` as well as OAuth). `auth init` takes the file to install as its positional argument instead.

| Environment variable | Purpose |
| --- | --- |
| `YTUP_HOME` | Absolute path overriding the default `~/.ytup` (`%USERPROFILE%/.ytup` on Windows) settings folder. |
| `YTUP_PROFILE` | Overrides the active profile saved in `config.json` (overridden by `--profile`). |
| `YTUP_CLIENT_SECRET` | Overrides per-profile and shared installed `client_secret.json` files (overridden by `--client-secret`). |

## `upload` options

`--video` (`-v`) is an option rather than a positional argument so every value has a name matching its JSON field and a value passed to `--tags` or `--caption` is never misread as the video path.

| Option | JSON field | Notes |
| --- | --- | --- |
| `--video, -v <file>` | `video` | Optional on the command line; can come from JSON or a prompt. |
| `--meta, -m <file>` | | JSON metadata file. Relative paths inside it resolve against its folder. |
| `--title, -t` | `title` | 1 to 100 characters, without `<` or `>`. |
| `--description, -d` | `description` | At most 5,000 characters, without `<` or `>`. |
| `--description-file <file>` | `descriptionFile` | Text (`.txt`, `.md`) file holding the description (at most 64 KB). |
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
| `--profile <name>` | | Profile name (kebab-case). Defaults to `YTUP_PROFILE`, then the active profile. |
| `--client-secret <path>` | | Path to the Desktop app OAuth `client_secret.json`. Defaults to `YTUP_CLIENT_SECRET`, then `~/.ytup/profiles/<name>/client_secret.json`, then `~/.ytup/client_secret.json`. |

## `update` options

| Option | Notes |
| --- | --- |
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

## Exit codes

| Exit code | Meaning |
| --- | --- |
| `0` | Success, including `--dry-run`, "already uploaded", and "nothing to change" |
| `1` | The upload, update, or API call failed, or you declined the confirmation |
| `2` | Invalid metadata or options, a missing required value, or a missing `--yes` or `--force` without prompts |
| `3` | Sign-in is required or failed |
| `130` | Cancelled with Ctrl+C / SIGTERM |

## Option ordering

`--help` lists commands and options in task order rather than alphabetically (following [clig.dev](https://clig.dev/#help) and `dotnet` conventions; System.CommandLine preserves declaration order):

1. Positional arguments (shown in their own section).
2. Main options, in metadata file order (target/meta, details, localizations, attachments, visibility).
3. Detail options that most runs leave unset (status declarations such as `--made-for-kids`).
4. Run controls (`--no-input`, `--yes`, `--dry-run`, `--restart`, `--force`, `--json`).
5. Setup overrides (`--profile`, `--client-secret`).
6. Common options added automatically (`-?, -h, --help`, `--version` on root, `--verbose`).

Top-level commands are listed in usage order: `auth`, `defaults`, `upload`, `update`, then the `validate` and `schema` helpers.
