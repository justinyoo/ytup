# Commands and options

Complete CLI reference for every `ytup` command, option, environment variable, and exit code.

## Commands

Select any command for its dedicated options and behavior. Shared flags (`--json`, `--dry-run`, `--no-input`, `--profile`, `--client-secret`) are documented once under [Common options](#common-options).

| Command | Summary |
| --- | --- |
| [`ytup auth init`](#ytup-auth-init) | Install a Desktop app OAuth `client_secret.json` with owner-only permissions. |
| [`ytup auth login`](#ytup-auth-login) | Sign in with Google in your browser for a profile. |
| [`ytup auth switch`](#ytup-auth-switch) | Change the active profile. |
| [`ytup auth list`](#ytup-auth-list) | List profiles, active marker (`*`), accounts, channels, and defaults. |
| [`ytup auth status`](#ytup-auth-status) | Inspect a profile's OAuth client, permissions, sign-in state, and defaults. |
| [`ytup auth logout`](#ytup-auth-logout) | Revoke access at Google and delete local token(s), keeping defaults and client files. |
| [`ytup auth remove`](#ytup-auth-remove) | Revoke and permanently delete a profile and its local folder. |
| [`ytup defaults [show]`](#ytup-defaults-show) | Show configured upload defaults for a profile. |
| [`ytup defaults set`](#ytup-defaults-set) | Set or merge validated per-profile upload defaults. |
| [`ytup defaults clear`](#ytup-defaults-clear) | Clear all or selected upload defaults for a profile. |
| [`ytup upload`](#upload-command) | Validate, upload as private with auto-resume, attach assets, and publish or schedule. |
| [`ytup update`](#update-command) | Read current YouTube values, preview a before/after diff, and edit an uploaded video. |
| [`ytup playlist list`](#ytup-playlist-list) | List playlists owned by the signed-in channel. |
| [`ytup playlist show`](#ytup-playlist-show) | Show metadata, localizations, and optionally video items for a playlist. |
| [`ytup playlist create`](#ytup-playlist-create) | Create a new playlist with title, description, privacy, language, and localizations. |
| [`ytup playlist update`](#ytup-playlist-update) | Read current playlist values, preview a diff, and edit playlist metadata or localizations. |
| [`ytup playlist add`](#ytup-playlist-add) | Add one or more videos to a playlist (with optional 1-based position). |
| [`ytup playlist remove`](#ytup-playlist-remove) | Remove one or more videos from a playlist by video ID or playlist item ID. |
| [`ytup playlist move`](#ytup-playlist-move) | Move a video to a new 1-based position in a manually ordered playlist. |
| [`ytup validate`](#validate-command) | Validate a video or playlist JSON metadata file locally against its schema and YouTube limits. |
| [`ytup schema`](#schema-command) | Print or write the JSON Schema for video or playlist metadata files. |

## Common options

| Option | Applies to | Notes |
| --- | --- | --- |
| `--help`, `-h`, `-?` | All commands | Print command usage and exit. |
| `--verbose` | All commands | Print detailed diagnostic logs (tokens and secrets are still redacted). |
| `--version` | Root (`ytup`) | Print the installed CLI version (`ytup --version`). |
| `--json` | All except `schema` | Write machine-readable JSON output to stdout. See [Scripts and automation](../guides/automation.md#machine-readable---json). |
| `--dry-run` | Mutating commands | Preview changes without writing on `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`, `upload`, `update`, and `playlist create`/`update`/`add`/`remove`/`move`. |
| `--no-input` | `auth init`, `auth remove`, `upload`, `update`, `playlist *` | Never prompt or open a browser; missing required values or confirmation flags exit with code `2` or `3`. |
| `--profile <name>` | Profile-aware commands | Target profile (kebab-case) for `auth` (except `list`), `defaults`, `upload`, `update`, and `playlist`; required on `auth switch` and `auth remove`. Overrides [`YTUP_PROFILE`](#environment-variables). |
| `--client-secret <path>` | OAuth & `validate` | Path to Desktop app `client_secret.json` for `auth login`/`status`/`logout`/`remove`, `upload`, `update`, `playlist`, and `validate`. Overrides [`YTUP_CLIENT_SECRET`](#environment-variables) (`auth init` uses a positional argument). |

## `auth` commands

Manage Desktop app OAuth client files, Google sign-ins, and named profiles.

### `ytup auth init`

Usage: `ytup auth init [file]`

Installs the downloaded OAuth client file as `~/.ytup/client_secret.json` (or `~/.ytup/profiles/<name>/client_secret.json` with `--profile`), readable only by you, and deletes the download. Without `[file]`, offers the newest `client_secret*.json` in your Downloads folder or fixes permissions on an already-installed client.

| Option | Notes |
| --- | --- |
| `[file]` | Optional path to a downloaded Desktop app OAuth JSON file. |
| `--keep` | Keep the source download file instead of deleting it after install. |
| `--force` | Replace a different installed client ID without asking (deletes affected local sign-ins). |

**Common options**: `--profile`, `--no-input`, `--dry-run`, `--json` (see [Common options](#common-options)).

### `ytup auth login`

Usage: `ytup auth login`

Signs in with Google in your browser for a profile. Requests `youtube.force-ssl`, `openid`, and `email` by default. Prompts for a profile name on first sign-in (default: `default`).

| Option | Notes |
| --- | --- |
| `--switch` | Activate this profile immediately after signing in. |
| `--upload-only` | Request least-privilege `youtube.upload` + `youtube.readonly` (private uploads, thumbnails, and read-only `update --dry-run` without captions). |
| `--force` | Sign in again without prompting when the profile is already signed in. |
| `--timeout <seconds>` | Override the 5-minute browser sign-in timeout (`10` to `3,600` seconds). |

**Common options**: `--profile`, `--json`, `--client-secret` (see [Common options](#common-options)).

### `ytup auth switch`

Usage: `ytup auth switch --profile <name>`

Makes an existing profile the active one.

**Common options**: `--profile` (required), `--json` (see [Common options](#common-options)).

### `ytup auth list`

Usage: `ytup auth list`

Lists existing profiles, marks the active one (`*`), and shows sign-in status, Google account, YouTube channel, OAuth client source, and configured defaults.

- **Common options**: `--json` (see [Common options](#common-options)).

### `ytup auth status`

Usage: `ytup auth status`

Shows the active (or specified) profile's client secret file, permissions warning, sign-in status, Google account, YouTube channel, granted permissions, and upload defaults summary. Token values are never shown.

- **Common options**: `--profile`, `--json`, `--client-secret` (see [Common options](#common-options)).

### `ytup auth logout`

Usage: `ytup auth logout`

Revokes access at Google and deletes the local token for one profile, or for every signed-in profile with `--all`. Keeps upload defaults and OAuth client files.

| Option | Notes |
| --- | --- |
| `--all` | Sign out every signed-in profile at once (cannot be combined with `--profile`). |
| `--no-revoke` | Delete only local token(s) without revoking the grant at Google. |

**Common options**: `--profile`, `--dry-run`, `--json`, `--client-secret` (see [Common options](#common-options)).

### `ytup auth remove`

Usage: `ytup auth remove --profile <name>`

Permanently removes any profile (including `default`): revokes and deletes its token and deletes its local folder (upload defaults, saved progress, and any per-profile OAuth client). If the removed profile was active, switches to the first remaining profile or clears the active selection.

| Option | Notes |
| --- | --- |
| `--profile <name>` | Required. Name of the profile to remove. |
| `--force` | Skip the confirmation prompt. |
| `--no-revoke` | Delete local files without revoking the grant at Google. |

**Common options**: `--no-input`, `--dry-run`, `--json`, `--client-secret` (see [Common options](#common-options)).

## `defaults` commands

Manage reusable per-profile upload defaults (applied only during `ytup upload`, never `ytup update`).

### `ytup defaults show`

Usage: `ytup defaults [show]`

Shows the upload defaults configured for the active or specified profile (`show` is optional).

- **Common options**: `--profile`, `--json` (see [Common options](#common-options)).

### `ytup defaults set`

Usage: `ytup defaults set [default options]`

Sets or merges upload defaults for a profile (validated before saving). Omitted fields keep their existing values; setting `--description` replaces a saved `--description-file` and vice versa.

- **Accepted field options**: `--description` (`-d`), `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, and `--license` (same value rules as [`upload` command](#upload-command)).
- **Common options**: `--profile`, `--dry-run`, `--json` (see [Common options](#common-options)).

### `ytup defaults clear`

Usage: `ytup defaults clear [--all | <field flags>]`

Clears all or selected upload defaults for a profile.

| Option | Notes |
| --- | --- |
| `--all` | Clear every saved upload default for the profile. |
| `<field flags>` | One or more field flags to clear: `--description`, `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`. |

**Common options**: `--profile`, `--dry-run`, `--json` (see [Common options](#common-options)).

## `upload` command

Usage: `ytup upload [options]`

Validates inputs, shows a summary (with profile, account, channel, steps, and quota), uploads as private with step-by-step resume, attaches thumbnail, captions, and playlist, then publishes or schedules.

`--video` (`-v`) is a named option rather than a positional argument so every input is explicit and a value passed to `--tags` or `--caption` is never misread as the video path. For the corresponding `--meta` JSON fields, see [JSON metadata and schema](metadata-schema.md#schema-fields).

| Option | Notes |
| --- | --- |
| `--video`, `-v` `<file>` | Optional on the command line; can come from JSON or a prompt. |
| `--meta`, `-m` `<file>` | JSON metadata file. Relative paths inside it resolve against its folder. |
| `--title`, `-t` | 1 to 100 characters, without `<` or `>`. |
| `--description`, `-d` | At most 5,000 characters, without `<` or `>`. |
| `--description-file` `<file>` | Text (`.txt`, `.md`) file holding the description (at most 64 KB). |
| `--tags` `<tags>` | Separated by commas or spaces; repeatable. Replaces the metadata file's tags. |
| `--category` | Category ID (`"28"`) or a well-known name (`"Science & Technology"`). |
| `--language` | BCP-47 code (such as `ko` or `en-US`). Sets both `snippet.defaultLanguage` and `snippet.defaultAudioLanguage`. Required when `localizations` is set. |
| `--localized-title` `<lang>=<title>` | Accepts multiple space-separated values or repeated flags. 1 to 100 characters, without `<` or `>`. Merges with `--meta` by language. |
| `--localized-description` `<lang>=<text>` | Accepts multiple space-separated values or repeated flags. 1 to 5,000 characters, without `<` or `>`. Merges with `--meta` by language; don't combine with `--localized-description-file` for the same language. |
| `--localized-description-file` `<lang>=<file>` | Accepts multiple space-separated values or repeated flags. Text (`.txt`, `.md`) file holding the localized description. Merges with `--meta` by language; don't combine with `--localized-description` for the same language. |
| `--thumbnail` `<file>` | `.jpg`, `.jpeg`, or `.png`, at most 50 MB (2 MB for videos in the Movies category). Requires a verified channel. |
| `--caption` `<lang>=<file>` | Accepts multiple space-separated values (`en=en.srt ko=ko.vtt`) or repeated flags. Replaces the metadata file's track for the same language. |
| `--playlist` | Playlist ID or a playlist URL containing `list=`. |
| `--privacy` | `private` (default), `unlisted`, or `public`. Uploads are always private until the last step. |
| `--publish-at` `<datetime>` | ISO 8601 date and time, for example `2028-01-15T09:00:00+09:00` (local time if no offset). Schedules a public release. |
| `--made-for-kids` `<bool>` | `true` or `false`. Not sent unless set. |
| `--synthetic-media` `<bool>` | AI disclosure (`true` or `false`). Not sent unless set. |
| `--embeddable` `<bool>` | `true` or `false`. Not sent unless set. |
| `--public-stats-viewable` `<bool>` | `true` or `false`. Not sent unless set. |
| `--license` | `youtube` or `creativeCommon`. Not sent unless set. |
| `--yes`, `-y` | Skip the confirmation prompt. |
| `--restart` | Discard saved progress for this video file (for the selected profile) and start a new upload. |

**Common options**: `--no-input`, `--dry-run` (validates and prints the plan without signing in or uploading), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

## `update` command

Usage: `ytup update [options]`

Reads current values from YouTube, shows a before/after diff and quota estimate, and edits metadata, localizations, thumbnail, captions, playlists, or visibility on an uploaded video. For the corresponding `--meta` JSON fields, see [JSON metadata and schema](metadata-schema.md#schema-fields).

| Option | Notes |
| --- | --- |
| `--video-id` `<id-or-url>` | Bare 11-character YouTube video ID or URL (`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/`, or Studio URL). |
| `--video`, `-v` `<file>` | Local video file previously uploaded with `ytup` in the selected profile; resolves the video ID from saved progress. |
| `--meta`, `-m` `<file>` | JSON metadata file. Relative paths resolve against its folder. Options override its values. |
| `--title`, `-t` | New title: 1 to 100 characters, without `<` or `>`. |
| `--description`, `-d` | New description: at most 5,000 characters, without `<` or `>`. |
| `--description-file` `<file>` | Read the new description from a `.txt` or `.md` file. |
| `--clear-description` | Clear the existing description. |
| `--tags` `<tags>` | Replace tags (comma- or space-separated; repeatable). |
| `--clear-tags` | Clear all existing tags. |
| `--category` | Category ID or well-known name. |
| `--language` | Default BCP-47 language code (`snippet.defaultLanguage` and `snippet.defaultAudioLanguage`). |
| `--localized-title` `<lang>=<title>` | Merge a localized title by language; repeatable. |
| `--localized-description` `<lang>=<text>` | Merge a localized description by language; repeatable. |
| `--localized-description-file` `<lang>=<file>` | Read a localized description from a `.txt` or `.md` file; repeatable. |
| `--remove-localization` `<lang>` | Remove a localization by BCP-47 language code; repeatable. |
| `--thumbnail` `<file>` | Upload a new custom thumbnail (`.jpg`, `.jpeg`, or `.png`; at most 50 MB, or 2 MB for Movies). Requires a verified channel. |
| `--force-thumbnail` | Re-upload `--meta`'s thumbnail even when it matches the saved fingerprint. |
| `--caption` `<lang>=<file>` | Add a caption track or replace a matching non-ASR track for that language (at most 20 MiB when replacing); repeatable. |
| `--playlist` `<playlist>` | Add the video to one or more playlists (ID or URL; repeatable; skips if already present). |
| `--remove-playlist` `<playlist>` | Remove the video from one or more playlists (ID or URL; repeatable). |
| `--privacy` | `private`, `unlisted`, or `public`. Cancels an existing publish schedule unless `--publish-at` is also set. |
| `--publish-at` `<datetime>` | Schedule a future public release (ISO 8601; local time if no offset). |
| `--made-for-kids` `<bool>` | Declare whether the video is made for kids (`true` or `false`). |
| `--synthetic-media` `<bool>` | Disclose realistic altered or synthetic (AI-generated) content (`true` or `false`). |
| `--embeddable` `<bool>` | Whether other sites can embed the video (`true` or `false`). |
| `--public-stats-viewable` `<bool>` | Whether extended statistics are publicly viewable (`true` or `false`). |
| `--license` | `youtube` or `creativeCommon`. |
| `--yes`, `-y` | Skip the confirmation prompt (required with `--no-input` or `--json` to apply live writes). |

**Common options**: `--no-input`, `--dry-run` (signs in with read permission to print the diff without writing), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

## `playlist` commands

List, inspect, create, and update YouTube playlists and manage their video items. Playlist deletion (`playlists.delete`) is intentionally excluded.

### `ytup playlist list`

Usage: `ytup playlist list [options]`

Lists playlists owned by the signed-in channel (`playlists.list`, `youtube.readonly`, 1 quota unit per page of 50).

| Option | Notes |
| --- | --- |
| `--privacy` | Filter playlists by privacy: `private`, `unlisted`, or `public`. |
| `--limit` `<count>` | Maximum number of playlists to return (`1` or greater). |

**Common options**: `--no-input`, `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

### `ytup playlist show`

Usage: `ytup playlist show [options]`

Shows metadata, localizations, and optionally video items for a playlist (`playlists.list`, 1 unit; `youtube.readonly`).

| Option | Notes |
| --- | --- |
| `--playlist-id` `<id-or-url>` | Playlist ID, `youtube.com/playlist?list=<id>`, or `studio.youtube.com/playlist/<id>/videos`. Prompted interactively when omitted. |
| `--items` | Include video items in the playlist (`playlistItems.list`, 1 unit per page of 50) with 1-based positions and item IDs. |
| `--limit` `<count>` | Maximum number of items to fetch (`1` or greater; requires `--items`). |

**Common options**: `--no-input`, `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

### `ytup playlist create`

Usage: `ytup playlist create [options]`

Creates a new playlist (`playlists.insert`, 50 quota units, `youtube.force-ssl`).

| Option | Notes |
| --- | --- |
| `--meta`, `-m` `<file>` | JSON playlist metadata file (`ytup-playlist.schema.json`). Relative paths inside it resolve against its folder. CLI options override its values. |
| `--title`, `-t` | Required (or from `--meta` / prompt). 1 to 150 characters, without `<`, `>`, or `U+2028`. |
| `--description`, `-d` | At most 5,000 characters, without `<` or `>`. |
| `--description-file` `<file>` | Read the description from a `.txt` or `.md` file (at most 64 KB). |
| `--privacy` | `private` (default), `unlisted`, or `public`. |
| `--language` | Default BCP-47 language code (`snippet.defaultLanguage`). Required when localizations are set. |
| `--localized-title` `<lang>=<title>` | Localized title (1 to 150 characters). Accepts multiple space-separated values or repeated flags; merges with `--meta` by language. |
| `--localized-description` `<lang>=<text>` | Optional localized description (at most 5,000 characters). Accepts multiple space-separated values or repeated flags; merges with `--meta` by language. |
| `--localized-description-file` `<lang>=<file>` | Read a localized description from a `.txt` or `.md` file. Accepts multiple space-separated values or repeated flags; merges with `--meta` by language. |
| `--yes`, `-y` | Skip the confirmation prompt (required with `--no-input` or `--json` for live writes). |

**Common options**: `--no-input`, `--dry-run` (validates locally and prints the plan without signing in or writing), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

### `ytup playlist update`

Usage: `ytup playlist update [options]`

Reads current values from YouTube (`playlists.list`, 1 unit, `youtube.readonly`), previews a before/after diff, preserves untouched `description`, `defaultLanguage`, and `localizations`, and updates the playlist (`playlists.update`, 50 units, `youtube.force-ssl`).

| Option | Notes |
| --- | --- |
| `--playlist-id` `<id-or-url>` | Playlist ID or URL. Prompted interactively when omitted. |
| `--meta`, `-m` `<file>` | JSON playlist metadata file (`ytup-playlist.schema.json`). Relative paths resolve against its folder. CLI options override its values; `"description": ""` or `"language": ""` clears those fields. |
| `--title`, `-t` | New title: 1 to 150 characters, without `<`, `>`, or `U+2028`. |
| `--description`, `-d` | New description: at most 5,000 characters, without `<` or `>`. |
| `--description-file` `<file>` | Read the new description from a `.txt` or `.md` file. |
| `--clear-description` | Clear the existing description. |
| `--privacy` | `private`, `unlisted`, or `public`. |
| `--language` | Default BCP-47 language code (`snippet.defaultLanguage`). |
| `--clear-language` | Clear the default language (allowed only when no localizations remain). |
| `--localized-title` `<lang>=<title>` | Merge a localized title by language. Accepts multiple space-separated values or repeated flags. |
| `--localized-description` `<lang>=<text>` | Merge a localized description by language. Accepts multiple space-separated values or repeated flags. |
| `--localized-description-file` `<lang>=<file>` | Read a localized description from a `.txt` or `.md` file. Accepts multiple space-separated values or repeated flags. |
| `--remove-localization` `<lang>` | Remove a localization by BCP-47 language code. Accepts multiple space-separated values or repeated flags. |
| `--yes`, `-y` | Skip the confirmation prompt (required with `--no-input` or `--json` for live writes). |

**Common options**: `--no-input`, `--dry-run` (reads with `youtube.readonly` and prints the diff without writing), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

### `ytup playlist add`

Usage: `ytup playlist add [options]`

Inspects the playlist (`playlists.list` and `playlistItems.list`, `youtube.readonly`) and adds one or more videos (`playlistItems.insert`, 50 units per added video, `youtube.force-ssl`).

| Option | Notes |
| --- | --- |
| `--playlist-id` `<id-or-url>` | Target playlist ID or URL. Prompted interactively when omitted. |
| `--video-id` `<id-or-url>` | One or more YouTube video IDs or URLs. Accepts multiple space-separated values or repeated flags; skips videos already in the playlist unless `--allow-duplicates` is set. |
| `--position` `<number>` | Optional 1-based target position (`1` = first video). Requires Manual ordering in YouTube Studio. Multiple videos insert sequentially starting at `<number>`. |
| `--allow-duplicates` | Insert videos even if they are already in the playlist. |
| `--yes`, `-y` | Skip the confirmation prompt (required with `--no-input` or `--json` for live writes). |

**Common options**: `--no-input`, `--dry-run` (reads with `youtube.readonly` and previews additions without writing), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

### `ytup playlist remove`

Usage: `ytup playlist remove [options]`

Inspects the playlist (`playlists.list` and `playlistItems.list`, `youtube.readonly`) and detaches one or more videos (`playlistItems.delete`, 50 units per item, `youtube.force-ssl`). Does not delete the video or the playlist.

| Option | Notes |
| --- | --- |
| `--playlist-id` `<id-or-url>` | Target playlist ID or URL. Prompted interactively when omitted. |
| `--video-id` `<id-or-url>` | One or more video IDs or URLs to remove from the playlist. Accepts multiple space-separated values or repeated flags. |
| `--item-id` `<item-id>` | Specific playlist item ID(s) (from `playlist show --items`) to remove. Accepts multiple space-separated values or repeated flags. |
| `--yes`, `-y` | Skip the confirmation prompt (required with `--no-input` or `--json` for live writes). |

**Common options**: `--no-input`, `--dry-run` (reads with `youtube.readonly` and previews removals without writing), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

### `ytup playlist move`

Usage: `ytup playlist move [options]`

Reads playlist items (`playlists.list` and `playlistItems.list`, `youtube.readonly`) and moves one video to a new 1-based position in a manually ordered playlist (`playlistItems.update`, `part=snippet`, 50 units, `youtube.force-ssl`).

| Option | Notes |
| --- | --- |
| `--playlist-id` `<id-or-url>` | Target playlist ID or URL. Prompted interactively when omitted. |
| `--video-id` `<id-or-url>` | Video ID or URL to move. Don't combine with `--item-id`. |
| `--item-id` `<item-id>` | Specific playlist item ID (from `playlist show --items`) to move. Required when the same video appears multiple times in the playlist. |
| `--position` `<number>` | Target 1-based position (`1` = first video). Requires Manual ordering in YouTube Studio. |
| `--yes`, `-y` | Skip the confirmation prompt (required with `--no-input` or `--json` for live writes). |

**Common options**: `--no-input`, `--dry-run` (reads with `youtube.readonly` and previews the position change without writing), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

## `validate` command

Usage: `ytup validate [--playlist] <meta.json>`

Checks a video or playlist metadata file against its schema and YouTube's limits locally without signing in or calling YouTube.

| Argument / Option | Notes |
| --- | --- |
| `<meta.json>` | Required path to the JSON metadata file to validate. |
| `--playlist` | Validate against the playlist schema (`ytup-playlist.schema.json`) and playlist limits instead of video metadata. |

**Common options**: `--json`, `--client-secret` (see [Common options](#common-options)).

## `schema` command

Usage: `ytup schema [--playlist] [--output <file>]`

Prints the JSON Schema for video or playlist metadata files to stdout, or writes it to a file.

| Option | Notes |
| --- | --- |
| `--playlist` | Output the playlist metadata schema (`ytup-playlist.schema.json`) instead of the video metadata schema. |
| `--output`, `-o` `<file>` | Write the generated schema to `<file>` instead of printing to stdout. |

**Common options**: `--help`, `--verbose` (does not accept `--json` or `--dry-run`; see [Common options](#common-options)).

## Environment variables

| Variable | CLI override | Purpose |
| --- | --- | --- |
| `YTUP_HOME` | — | Absolute path overriding the default `~/.ytup` (`%USERPROFILE%/.ytup` on Windows) settings folder. |
| `YTUP_PROFILE` | [`--profile`](#common-options) | Overrides the active profile saved in `config.json`. |
| `YTUP_CLIENT_SECRET` | [`--client-secret`](#common-options) | Overrides per-profile and shared installed `client_secret.json` files. |

## Exit codes

| Exit code | Meaning |
| --- | --- |
| `0` | Success, including `--dry-run`, "already uploaded", and "nothing to change". |
| `1` | The upload, update, or API call failed, or you declined the confirmation. |
| `2` | Invalid metadata or options, a missing required value, or a missing `--yes` or `--force` without prompts. |
| `3` | Sign-in is required or failed. |
| `130` | Canceled with Ctrl+C / SIGTERM. |

## Option ordering

`--help` lists commands and options in task order rather than alphabetically (following [clig.dev](https://clig.dev/#help) and `dotnet` conventions; System.CommandLine preserves declaration order):

1. Positional arguments (shown in their own section).
2. Main options, in metadata file order (target/meta, details, localizations, attachments, visibility).
3. Detail options that most runs leave unset (status declarations such as `--made-for-kids`).
4. Run controls (`--no-input`, `--yes`, `--dry-run`, `--restart`, `--force`, `--json`).
5. Setup overrides (`--profile`, `--client-secret`).
6. Common options added automatically (`--help`, `-h`, `-?`, `--version` on root, `--verbose`).

Top-level commands are listed in usage order: `auth`, `defaults`, `upload`, `update`, `playlist`, then the `validate` and `schema` helpers.
