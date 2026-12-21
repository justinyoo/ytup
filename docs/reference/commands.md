# Commands and options

Complete CLI reference for every `ytup` command, option, environment variable, and exit code.

## Commands

Click any command for its dedicated options and behavior. Shared flags (`--json`, `--dry-run`, `--no-input`, `--profile`, `--client-secret`) are documented once under [Common options](#common-options).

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
| [`ytup upload`](#upload-options) | Validate, upload as private with auto-resume, attach assets, and publish or schedule. |
| [`ytup update`](#update-options) | Read current YouTube values, preview a before/after diff, and edit an uploaded video. |
| [`ytup validate`](#ytup-validate) | Validate a JSON metadata file locally against the schema and YouTube limits. |
| [`ytup schema`](#ytup-schema) | Print or write the JSON Schema for metadata files. |

## Common options

| Option | Applies to | Notes |
| --- | --- | --- |
| `--help, -h, -?` | Every command | Print command usage and exit. |
| `--verbose` | Every command | Print detailed diagnostic logs (tokens and secrets are still redacted). |
| `--version` | Root (`ytup --version`) | Print the installed CLI version. |
| `--json` | Every command except `schema` | Write machine-readable JSON output to stdout. See [Scripts and automation](../guides/automation.md#machine-readable---json). |
| `--dry-run` | `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`, `upload`, `update` | Preview file, state, or API changes without writing. Not accepted by read-only commands, `auth login`, or `auth switch`. |
| `--no-input` | `auth init`, `auth remove`, `upload`, `update` | Never prompt or open a browser; missing required values or confirmation flags exit with code `2` or `3`. |
| `--profile <name>` | All `auth` (except `auth list`), `defaults`, `upload`, `update` | Target profile name (kebab-case); required on `auth switch` and `auth remove`. Overrides [`YTUP_PROFILE`](#environment-variables) and the active profile. |
| `--client-secret <path>` | `auth login`, `auth status`, `auth logout`, `auth remove`, `upload`, `update`, `validate` | Path to the Desktop app OAuth `client_secret.json` (used by OAuth and `InputFileGuard`). Overrides [`YTUP_CLIENT_SECRET`](#environment-variables) and installed files (`auth init` takes the file as its positional argument instead). |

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

- Requires `--profile <name>`.
- **Common options**: `--profile`, `--json` (see [Common options](#common-options)).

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

- **Accepted field options**: `--description` (`-d`), `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, and `--license` (same value rules as [`upload` options](#upload-options)).
- **Common options**: `--profile`, `--dry-run`, `--json` (see [Common options](#common-options)).

### `ytup defaults clear`

Usage: `ytup defaults clear [--all | <field flags>]`

Clears all or selected upload defaults for a profile.

| Option | Notes |
| --- | --- |
| `--all` | Clear every saved upload default for the profile. |
| `<field flags>` | One or more field flags to clear: `--description`, `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`. |

**Common options**: `--profile`, `--dry-run`, `--json` (see [Common options](#common-options)).

## `upload` options

Usage: `ytup upload [options]`

Validates inputs, shows a summary (with profile, account, channel, steps, and quota), uploads as private with step-by-step resume, attaches thumbnail, captions, and playlist, then publishes or schedules.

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
| `--yes, -y` | | Skip the confirmation prompt. |
| `--restart` | | Discard saved progress for this video file (for the selected profile) and start a new upload. |

**Common options**: `--no-input`, `--dry-run` (validates and prints the plan without signing in or uploading), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

## `update` options

Usage: `ytup update [options]`

Reads current values from YouTube, shows a before/after diff and quota estimate, and edits metadata, localizations, thumbnail, captions, playlists, or visibility on an uploaded video.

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
| `--yes, -y` | Skip the confirmation prompt (required with `--no-input` or `--json` to apply live writes). |

**Common options**: `--no-input`, `--dry-run` (signs in with read permission to print the diff without writing), `--json`, `--profile`, `--client-secret` (see [Common options](#common-options)).

## `validate` and `schema` commands

### `ytup validate`

Usage: `ytup validate <meta.json>`

Checks a metadata file against the schema and YouTube's limits locally without signing in or uploading.

| Argument | Notes |
| --- | --- |
| `<meta.json>` | Required path to the JSON metadata file to validate. |

**Common options**: `--json`, `--client-secret` (see [Common options](#common-options)).

### `ytup schema`

Usage: `ytup schema [--output <file>]`

Prints the JSON Schema for metadata files to stdout, or writes it to a file.

| Option | Notes |
| --- | --- |
| `--output, -o <file>` | Write the generated schema to `<file>` instead of printing to stdout. |

## Environment variables

| Variable | CLI override | Purpose |
| --- | --- | --- |
| `YTUP_HOME` | — | Absolute path overriding the default `~/.ytup` (`%USERPROFILE%/.ytup` on Windows) settings folder. |
| `YTUP_PROFILE` | [`--profile`](#common-options) | Overrides the active profile saved in `config.json`. |
| `YTUP_CLIENT_SECRET` | [`--client-secret`](#common-options) | Overrides per-profile and shared installed `client_secret.json` files. |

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
