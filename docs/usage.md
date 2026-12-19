# Usage

Complete command and metadata reference for `ytup`. For initial OAuth setup and revoking access, see [Google Cloud setup](google-cloud-setup.md). For architecture and design decisions, see [docs/design.md](design.md).

## Running without installing

With the .NET 10 SDK or later, run `ytup` directly from nuget.org with `dnx` (self-contained packages are picked automatically on Windows, macOS, and Linux `x64`/`arm64`; other platforms use the framework-dependent fallback and need the .NET 11 runtime or later):

```bash
dnx ytup auth status
dnx ytup -- --help
```

Put `--` before flags such as `--help` so they go to `ytup` rather than `dnx`.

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
.\src\YouTubeUpload.Cli\bin\Debug\net11.0\ytup.exe auth status
```

Where this documentation shows `ytup`, use the form you chose. All of them share the settings folder `~/.ytup`, so you stay signed in.

## Commands

| Command | What it does |
|---|---|
| `ytup auth init [file] [--keep] [--force] [--no-input]` | Installs the OAuth client file you downloaded as `~/.ytup/client_secret.json`, readable only by you, and deletes the download (`--keep` keeps it). Without a file, it offers the newest `client_secret*.json` in your Downloads folder, or fixes the permissions of an installed client. `--force` replaces a different installed client without asking (deleting its local sign-in). |
| `ytup auth login [--force-ssl] [--force] [--timeout <seconds>]` | Signs in with Google in your browser. Asks only for `youtube.upload` unless you add `--force-ssl`. `--force` signs in again, and `--timeout <seconds>` changes the 5-minute wait (10 to 3,600 seconds). |
| `ytup auth status` | Shows the client secret file (with a warning if other users can read it), whether you're signed in, and the granted permissions. Token values are never shown. |
| `ytup auth logout [--no-revoke]` | Revokes access at Google and deletes the local token. `--no-revoke` only deletes the local token. |
| `ytup upload [options]` | Validates, shows a summary, uploads as private, adds the thumbnail, captions, and playlist, then publishes or schedules. See [`upload` options](#upload-options). |
| `ytup validate <meta.json>` | Checks a metadata file against the schema and YouTube's limits without uploading. |
| `ytup schema [--output <file>]` | Prints the JSON Schema for metadata files, or writes it to a file (`-o` is short for `--output`). |

Every command takes `--help` (`-h`, `-?`) and `--verbose`, and `ytup --version` prints the version. `auth login`, `auth status`, `auth logout`, `upload`, and `validate` also take `--client-secret <path>` (or set `YTUP_CLIENT_SECRET`). Set `YTUP_HOME` to an absolute path to move the settings folder from `~/.ytup`.

Help lists each command's options in task order rather than alphabetically: the main options first, then details and run controls such as `--no-input`, and `--client-secret` last.

## Interactive mode

```bash
ytup upload
```

With no metadata, `ytup` asks for the video file, title, description, tags, thumbnail, captions, and privacy or schedule. If you give only the video (`ytup upload --video demo.mp4`), it skips the file question and asks for the rest. The description opens in `$VISUAL` or `$EDITOR`, or else in Notepad on Windows and in `nano` or `vi` elsewhere. `ytup` then shows a summary of every value and step and asks for confirmation. If your editor returns right away (for example VS Code without `--wait`, or Notepad opening the file as a tab in an existing window), `ytup` waits until you press Enter.

## Command-line options

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --tags dotnet ai \
  --thumbnail thumb.png \
  --caption en=en.srt ko=ko.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2028-01-15T09:00:00+09:00
```

- In PowerShell, end each line with a backtick (`` ` ``) instead of `\`, or put the command on one line.
- `-v` is short for `--video`.
- `--tags` and `--caption` take several values separated by spaces, or you can repeat them. Tags can also be separated by commas; quote a tag that contains a space.
- Replace `PL...` with your playlist's ID or URL.
- `--publish-at` must be in the future. Without an offset, it's your local time.
- When you pass any metadata besides the video, `ytup` prompts only for required values that are still missing: the video file and the title.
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
| `--language` | `language` | BCP-47 code (such as `ko` or `en-US`). Sets both `snippet.defaultLanguage` and `snippet.defaultAudioLanguage`. |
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
| `--restart` | | Discard saved progress for this video file and start a new upload. |
| `--client-secret <path>` | | Path to the Desktop app OAuth `client_secret.json`. Defaults to `YTUP_CLIENT_SECRET`, then `~/.ytup/client_secret.json`. |

## JSON metadata

```json
{
  "$schema": "https://raw.githubusercontent.com/justinyoo/ytup/main/schemas/ytup.schema.json",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "en",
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
- Values merge field by field in this order: **CLI options > JSON metadata > interactive prompts > defaults**. `description` and `descriptionFile` count as one field, `--caption` replaces the file's track for the same language, and `--privacy` or `--publish-at` replaces the whole `publish` setting.

A complete example, including a 10-second test video, is in [samples/](../samples/): `ytup upload --meta samples/video.json --dry-run`. Add `--video <your-video>` to try the same metadata with your own video.

## Scripts and automation

```bash
ytup upload --video demo.mp4 --meta video.json --no-input --yes
```

`--no-input` never prompts and never opens a browser: missing values and a missing sign-in are errors. Without a terminal, `ytup` also refuses to upload unless you pass `--yes`. Use `--dry-run` to see the summary without signing in or uploading.

### Exit codes

| Exit code | Meaning |
|---|---|
| 0 | Success, including `--dry-run` and "already uploaded" |
| 1 | The upload or an API call failed, or you declined the confirmation |
| 2 | Invalid metadata or options, a missing required value, or a missing `--yes` without prompts |
| 3 | Sign-in is required or failed |
| 130 | Cancelled with Ctrl+C |

## Resuming

Ctrl+C stops `ytup` at any prompt or step without an error message. If it doesn't stop, press Ctrl+C again to end it at once.

Progress is saved after every step. If a run fails or you press Ctrl+C, fix the problem and run the same command again: finished steps are skipped and an interrupted upload continues from where it stopped. If everything is already done, `ytup` says so instead of uploading a duplicate. `--restart` uploads the file as a new video (the earlier one stays on YouTube); the saved progress is discarded only when the new upload starts, so `--restart --dry-run` is safe to try.

The title, description, and tags are set by the upload step. Changing them after the video exists has no effect yet (there is no `update` command in this version).

## Limits worth knowing

- Custom thumbnails need a [verified channel](https://www.youtube.com/verify) and can be up to 50 MB (2 MB for videos in the Movies category).
- Descriptions can be up to 5,000 characters. YouTube's older API documentation said 5,000 bytes, so `ytup` warns when a description is over 5,000 bytes in UTF-8 (about 1,666 Korean characters). If YouTube rejects it, shorten it.
- YouTube silently drops tags longer than 100 characters, single-character ASCII or Latin-1 tags (such as `a`), and duplicates; `ytup` warns about them before the upload.
- `videos.insert` has its own quota of 100 calls a day by default. Other calls share 10,000 units a day; the summary shows the estimate (captions cost 400 units each).
- End screens and cards can't be set through the API.
