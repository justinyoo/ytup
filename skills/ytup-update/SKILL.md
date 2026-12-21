---
name: ytup-update
description: >-
  **WORKFLOW SKILL** - Inspect current YouTube video state, preview the before/after diff and quota
  with ytup update --dry-run --json, obtain explicit user confirmation, and apply metadata,
  localizations, thumbnail, caption, playlist, or visibility updates. USE FOR: editing an
  already-uploaded YouTube video by --video-id (ID or URL) or --video, updating or removing
  localizations, replacing captions or thumbnails, adding/removing playlists, changing privacy or
  canceling a schedule. DO NOT USE FOR: OAuth/profile setup (use ytup-setup), drafting a new
  upload video.json locally (use ytup-prepare), uploading a new video file (use ytup-upload).
metadata:
  version: "0.6.0"
---

> [!CAUTION]
> Live updates consume YouTube API quota and modify uploaded videos in place. Always verify
> sign-in with `auth status --json`, preview the live before/after diff and quota with
> `update --dry-run --no-input --json`, and obtain explicit user confirmation on the exact
> previewed arguments before running `--no-input --yes`. Never access files inside `~/.ytup`,
> `%USERPROFILE%/.ytup`, or `YTUP_HOME`.

# Edit an Uploaded YouTube Video with ytup

Update metadata, `localizations`, custom thumbnails, caption tracks, playlists, or visibility on an
already-uploaded video by reading the current live state with `--dry-run --no-input --json` first,
presenting the exact before/after diff and quota cost, and applying changes only after explicit
user approval.

Read [CLI conventions](references/cli-conventions.md) and
[Update constraints and quota](references/update-constraints-and-quota.md) before acting.

## Workflow

1. **Detect the `ytup` runner and verify profile**:
   - Resolve `ytup` -> `npx -y @ytup/cli` -> `dnx ytup --` -> `dotnet run --project src/YouTubeUpload.Cli --`.
   - Run `<runner> auth status [--profile <name>] --json`. If `signedIn` is `false` or
     `tokenProblem` is non-null, stop and hand off to [ytup-setup](../ytup-setup/SKILL.md) because
     `update --dry-run` requires an active sign-in to read current YouTube values.
   - If the user asks for an unsupported YouTube Data API v3 operation (replacing video media, end
     screens, cards, dubbed audio tracks, per-language thumbnails, or per-language tags), explain
     that it must be done in desktop YouTube Studio and do not attempt workarounds.

2. **Construct the update command and run mandatory `--dry-run --no-input --json`**:
   - Target the video with either `--video-id <id-or-url>` or `--video <file>` (never both).
   - Combine `--meta <file>` and/or explicit flags (`--title`, `--description`, `--description-file`,
     `--clear-description`, `--tags`, `--clear-tags`, `--category`, `--language`,
     `--localized-title`, `--localized-description`, `--localized-description-file`,
     `--remove-localization`, `--thumbnail`, `--force-thumbnail`, `--caption`, `--playlist`,
     `--remove-playlist`, `--privacy`, `--publish-at`, status flags).
   - Run:
     ```sh
     <runner> update [--profile <name>] (--video-id <id-or-url> | --video <file>) [changes...] --dry-run --no-input --json
     ```

3. **Inspect the dry-run diff and present for explicit user confirmation**:
   - If `ok: false`: inspect `exitCode` (`2` for validation or input errors in `issues[]`, `3` for
     expired or missing sign-in) and resolve before continuing.
   - If `isNoOp: true`: report `notes[]` and inform the user that the video already matches the
     requested settings (nothing to update).
   - If `channelMismatch: true`: prominently warn the user that the signed-in profile's channel
     does not match `videoChannel` and ask whether to switch `--profile`.
   - If `authorization.missingScopes` is non-empty: stop and ask the user to run
     `ytup auth login [--profile <name>]` to grant the needed write scopes before applying.
   - Present the full dry-run summary clearly:
     - Target **profile**, **video title**, **video ID / URL**, and **video channel**
     - Field-by-field `changes[]` (`field`: `current` -> `new`) and any `notes[]`
     - Planned `steps[]` (API calls and scopes)
     - `quota` (`readUnits` + `writeUnits` = `totalUnits` / 10,000 daily units)
     - Any `issues[]` or `warnings[]`
   - Ask for explicit user approval before running live.

4. **Apply the approved update (`--no-input --yes --json`)**:
   - Repeat the **exact** previewed arguments, replacing `--dry-run` with `--yes`:
     ```sh
     <runner> update [--profile <name>] (--video-id <id-or-url> | --video <file>) [changes...] --no-input --yes --json
     ```
   - On exit code `0`: report `videoId`, `watchUrl`, `studioUrl`, `appliedStepCount`, and any
     `warnings[]`.
   - On exit code `1`: report `step`, `videoId`, `error`, and `hint` (noting that earlier steps
     may have already succeeded on YouTube, and explaining API quirks such as Test & Compare title
     locks, forced-private errors, or 20 MiB caption update limits when applicable).

## Safety

- Never execute `ytup update` with `--yes` before running `update --dry-run --no-input --json`,
  displaying the before/after diff and quota estimate, and receiving explicit user approval.
- Never alter requested fields, target video, or `--profile` between dry-run and live execution;
  any change requires a fresh dry-run and confirmation.
- Never read or print files inside `~/.ytup` or `YTUP_HOME`.

## Exit Criteria

- Live video state was inspected via `update --dry-run --no-input --json`.
- User explicitly approved the exact diff and quota before any write ran (or `isNoOp: true` was
  confirmed with no writes).
- Final `videoId`, `watchUrl`, `studioUrl`, `appliedStepCount`, or exact failure recovery guidance
  were reported clearly.
