---
name: ytup-upload
description: >-
  **WORKFLOW SKILL** - Verify the active YouTube profile/channel, preview the upload plan with
  --dry-run --json, obtain explicit user approval, and upload, schedule, resume, or restart a video
  with ytup upload. USE FOR: uploading a local video to YouTube, scheduling a YouTube release,
  resuming an interrupted or failed ytup upload, re-uploading a video with --restart. DO NOT USE
  FOR: OAuth or profile setup (use ytup-setup), drafting or validating video.json without uploading
  (use ytup-prepare), editing an already-uploaded YouTube video (use ytup-update).
metadata:
  version: "0.7.0"
---

> [!CAUTION]
> Live uploads consume YouTube API quota (100 `videos.insert` calls/day, 10,000 units/day) and
> can publish or schedule videos. Always verify the channel with `auth status --json`, preview
> with `upload --dry-run --no-input --json`, and obtain explicit user confirmation on the exact
> previewed arguments before running `--no-input --yes`. Never access files inside `~/.ytup`,
> `%USERPROFILE%/.ytup`, or `YTUP_HOME`.

# Upload, Schedule, or Resume a YouTube Video with ytup

Execute quota-consuming YouTube uploads safely by verifying the target profile and channel first,
presenting the complete `--dry-run --no-input --json` plan, requiring explicit user confirmation,
and handling resume or exit-code recovery cleanly.

Read [CLI conventions](references/cli-conventions.md) and
[Upload workflow and recovery](references/upload-workflow-and-recovery.md) before acting.

## Workflow

1. **Detect the `ytup` runner**:
   - Resolve `ytup` -> `npx -y @ytup/cli` -> `dnx ytup --` -> `dotnet run --project src/YouTubeUpload.Cli --`.

2. **Verify target profile and channel (`auth status --json`)**:
   - Run `<runner> auth status [--profile <name>] --json`.
   - Confirm `profile`, `signedIn`, `identity.channelDisplay`, `identity.accountEmail`, and
     `grantedScopes`.
   - If `signedIn` is `false` or `tokenProblem` is non-null, stop and hand off to
     [ytup-setup](../ytup-setup/SKILL.md) so the user can sign in with `ytup auth login`.

3. **Run mandatory local dry-run (`upload --dry-run --no-input --json`)**:
   - Always preview the exact upload command before any live run:
     ```sh
     <runner> upload [--profile <name>] [--video <file>] [--meta <file>] [options] [--restart] --dry-run --no-input --json
     ```
   - Inspect the JSON response:
     - If `ok: false` (exit code 2): inspect `issues[]` and fix inputs (or hand off to
       [ytup-prepare](../ytup-prepare/SKILL.md) for metadata drafting).
     - If `alreadyUploaded: true`: inform the user of `watchUrl` and `visibility`. If
       `changedFieldsSinceUpload` is non-empty, present `suggestedUpdateCommand` and offer to hand
       off to [ytup-update](../ytup-update/SKILL.md). Use `--restart` only if the user explicitly
       wants to upload a new copy as a separate video.
     - If `authorization.missingScopes` is non-empty: stop and ask the user to run
       `ytup auth login [--profile <name>]` to grant the missing scope(s).

4. **Present the dry-run plan and require explicit user confirmation**:
   - Clearly display to the user:
     - Target **profile**, **account**, and **YouTube channel**
     - Video file and size, title, visibility/schedule (`privacy`, `publishAt`, `visibility`),
       thumbnail, captions, playlist, and `localizations` languages
     - Planned `steps[]` (API calls and scopes), `resuming` / `restart` status
     - Estimated `quota` (`units` / 10,000 daily units and `videoInsertCalls` / 100 daily inserts)
     - Any `issues[]` warnings (for example, UTF-8 description length, dropped tags, or a verified
       channel requirement)
   - Ask for explicit confirmation before executing. Never infer consent or pass `--yes` without
     approval on the exact dry-run plan.

5. **Execute the approved upload (`--no-input --yes --json`)**:
   - Repeat the **exact** previewed arguments, replacing `--dry-run` with `--yes`:
     ```sh
     <runner> upload [--profile <name>] [--video <file>] [--meta <file>] [options] [--restart] --no-input --yes --json
     ```
   - On exit code `0`: report `videoId`, `watchUrl`, `studioUrl`, `visibility`, `profile`, and any
     `warnings[]`.
   - On exit code `1` (step failure): inspect `error`, `hint`, `step`, and `videoId` in the JSON
     error response. Explain that progress is saved and the video remains **private** unless the
     publish step already ran, guide fixing the issue, and offer to re-run the same command to
     resume.
   - On exit code `3` (auth failure/expiry): explain the 7-day Testing token expiry or missing
     permission and hand off `ytup auth login` to the user.

## Safety

- Never run `ytup upload` with `--yes` before showing a fresh `--dry-run --no-input --json` plan
  and receiving explicit user approval.
- Never alter target `--profile`, `--privacy`, `--publish-at`, `--restart`, or metadata between
  the approved dry-run and the live `--yes` run; any change requires a new dry-run and approval.
- Never read or print files inside `~/.ytup` or `YTUP_HOME`.

## Exit Criteria

- Active profile/channel and required scopes were verified via `auth status --json` and
  `upload --dry-run --no-input --json`.
- User explicitly approved the dry-run plan before any write ran.
- Live result (`videoId`, `watchUrl`, `studioUrl`, `visibility`) or exact recovery/resume steps
  were reported clearly.
