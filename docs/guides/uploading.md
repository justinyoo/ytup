# Uploading videos

Upload, configure, and publish or schedule YouTube videos interactively, with command-line options, or from a JSON metadata file—with automatic step-by-step resume on failure.

Every upload is validated against YouTube's limits first, uploaded as **private**, updated with its thumbnail, captions, and playlist, and only then changed to `unlisted`, `public`, or a scheduled release. If any step fails or is interrupted, the video remains private.

## Interactive mode

Run `ytup upload` with no metadata flags to walk through every field:

```bash
ytup upload
```

- If you pass only the video (`ytup upload --video demo.mp4`), `ytup` skips the file question and asks for the rest: title, description, tags, thumbnail, captions, optional localized titles and descriptions, and privacy or schedule.
- The description opens in `$VISUAL` or `$EDITOR`, falling back to Notepad on Windows and `nano` or `vi` elsewhere. If your editor returns immediately (such as VS Code without `--wait` or tabbed Notepad), `ytup` waits until you press Enter.
- If you opt in to localizations, `ytup` prompts for the default `language` (unless profile defaults already set it), then asks for each language's code, title, and required description (written in your editor or read from a `.txt` or `.md` file).
- When your profile has [upload defaults](profiles-and-defaults.md#profile-upload-defaults), declining the editor keeps the default description, opening the editor pre-fills it as an editable template, leaving tags empty keeps the default tags, and the default privacy appears first in the visibility picker.
- Before uploading, `ytup` prints a summary of the target profile, account, channel, steps, required scopes, and quota, and asks for confirmation.

## Command-line options

Pass metadata directly on the command line for one-off uploads or shell scripts:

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

- When reading on GitHub, replace trailing `\` continuations with backticks (`` ` ``) in PowerShell, or put the command on one line (on the documentation website, switch to the **PowerShell** tab).
- `-v` is short for `--video`, `-m` for `--meta`, `-t` for `--title`, `-d` for `--description`, and `-y` for `--yes`.
- `--tags`, `--caption`, `--localized-title`, `--localized-description`, and `--localized-description-file` accept multiple space-separated values or repeated flags. Tags can also be comma-separated; quote any value containing a space.
- `--publish-at` must be in the future (local time if no UTC offset is given). YouTube schedules only public releases.
- When you pass any metadata flag besides `--video`, `ytup` prompts only for required values that are still missing: the video file, the title, and `language` when `localizations` is set (unless profile defaults supply it).

See [Commands and options](../reference/commands.md#upload-command) for every `upload` option.

## JSON metadata

Store reusable upload metadata in a JSON file with schema-backed validation and completion in VS Code:

```bash
# Optional: validate locally with 0 quota
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
ytup upload --video demo.mp4 --meta video.json
```

CLI options override JSON metadata field by field, and both override profile upload defaults. See [JSON metadata and schema](../reference/metadata-schema.md) for the full schema example, merge precedence, and path resolution rules.

Try the repository's built-in sample (including a 10-second test video, multilingual descriptions, thumbnail, and captions) in [`samples/`](../../samples/):

```bash
ytup upload --meta samples/video.json --dry-run
```

## Resuming and `--restart`

Pressing Ctrl+C stops `ytup` cleanly at any prompt or step with exit code `130`. If a command doesn't stop immediately, press Ctrl+C again (after half a second) to exit at once.

`ytup` saves upload progress after every completed step, isolated per profile:

- **Resume after failure or Ctrl+C**: fix the cause (for example, verify your channel for custom thumbnails or restore network connectivity) and run the exact same command again. Completed steps are skipped, and an interrupted file upload resumes from its saved resumable session.
- **Duplicate protection**: if every step is already complete for that file and profile, `ytup` reports the existing video URL and exits `0` instead of uploading a duplicate.
- **Changed metadata on an already-uploaded file**: if you edit `title`, `description`, `tags`, `category`, `language`, `localizations`, or status flags and re-run `ytup upload`, `ytup` warns that those changes were not applied and prints a `ytup update` command to apply them.
- **Start a new upload with `--restart`**: ignores saved progress and uploads the file as a brand-new video (the earlier video stays on YouTube). Saved progress is discarded only right before the live upload starts, so `--restart --dry-run` or declining the confirmation keeps your saved progress intact.

See [YouTube API limits and quota](../reference/limits-and-quota.md) for validation rules and quota details, and [Architecture overview](../architecture/overview.md#upload-flow) for how the resumable upload pipeline works internally.
