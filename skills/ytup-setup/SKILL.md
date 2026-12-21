---
name: ytup-setup
description: >-
  **WORKFLOW SKILL** - Detect or install ytup, guide Google Cloud Desktop OAuth setup, manage
  multi-account profiles and per-profile upload defaults, and troubleshoot authentication or file
  permission issues. USE FOR: checking ytup installation, setting up Google Cloud OAuth
  client_secret.json, running ytup auth status/list/init/login/switch/logout/remove, configuring
  ytup defaults, fixing 7-day Testing token expiry or client_secret permission warnings. DO NOT USE
  FOR: drafting or validating video.json metadata (use ytup-prepare), uploading or scheduling a new
  video (use ytup-upload), editing an already-uploaded YouTube video (use ytup-update).
metadata:
  version: "0.8.0"
---

> [!CAUTION]
> Never read, list, search, print, or edit files inside `~/.ytup`, `%USERPROFILE%/.ytup`, or
> `YTUP_HOME`, or echo `client_secret*.json` contents. Always preview mutating `auth` and
> `defaults` commands with `--dry-run --json` (plus `--no-input` on commands that accept it,
> such as `auth init` and `auth remove`) and obtain explicit user approval before running live.
> Always hand off browser OAuth sign-in (`ytup auth login`) to the user.

# Set Up ytup Authentication, Profiles, and Defaults

Guide installation detection, Google Cloud OAuth client setup, multi-channel profiles, per-profile
upload defaults, and authentication troubleshooting for `ytup` without ever touching `~/.ytup`
files directly.

Read [CLI conventions](references/cli-conventions.md) and
[Google Cloud OAuth checklist](references/google-cloud-oauth-checklist.md) before running commands.

## Workflow

1. **Detect the `ytup` runner**:
   - Check `ytup --version`, then `npx -y @ytup/cli --version` (Node.js 22+), then
     `dnx ytup -- --version` (.NET 10 SDK+), or `dotnet run --project src/YouTubeUpload.Cli -- --version`
     in a source clone.
   - If none is available, offer installation options:
     - Node.js 22+: `npm install --global @ytup/cli` (or run on demand with `npx -y @ytup/cli`)
     - .NET 10 SDK+: `dotnet tool install --global ytup` (or run on demand with `dnx ytup --`)

2. **Inspect current state with `--json`** (read-only):
   - Run `<runner> auth status --json` and `<runner> auth list --json`.
   - If checking defaults, run `<runner> defaults show --json` (add `--profile <name>` when targeting
     a specific profile).
   - Inspect `clientSecret.found`, `clientSecret.loosePermissions`, `signedIn`, `identity`,
     `grantedScopes`, `tokenProblem`, `envProfileOverride`, and `defaultsConfiguredFields`.

3. **Install or fix the OAuth client (`auth init`)**:
   - If `clientSecret.found` is `false`, walk the user through the **Desktop app** OAuth checklist
     in [Google Cloud OAuth checklist](references/google-cloud-oauth-checklist.md).
   - Once the user provides a downloaded `client_secret*.json` path (or wants to tighten permissions
     on an existing installed file), preview first without modifying anything:
     ```sh
     <runner> auth init <file> --no-input --dry-run --json
     ```
     (Add `--profile <name>` for a per-profile client, or `--keep` to retain the download.)
   - Present the dry-run summary (`change`, `installedPath`, `affectedSignInProfiles`, `requiresForce`,
     `downloadDeleted`, `permissions`) and ask for explicit confirmation before running without
     `--dry-run` (adding `--force` only when the user approves replacing a different client ID).

4. **Hand off browser sign-in (`auth login`)**:
   - Never attempt to automate Google sign-in screens. Give the user the exact command to run in
     their terminal:
     - Standard (full upload, captions, playlists, publish/schedule, update):
       `ytup auth login` or `ytup auth login --profile <name> --switch`
     - Private uploads and thumbnails only:
       `ytup auth login --upload-only`
   - After the user signs in, verify with `<runner> auth status --json` (and confirm the expected
     `identity.channelDisplay` and `grantedScopes`).

5. **Manage profiles and per-profile upload defaults**:
   - **Switch active profile**: verify existence in `auth list --json`, then run
     `<runner> auth switch --profile <name> --json`. Warn if `envProfileOverride` (`YTUP_PROFILE`)
     overrides the active profile.
   - **Set or clear upload defaults**: always preview first with
     `<runner> defaults set [--profile <name>] <options> --dry-run --json` or
     `<runner> defaults clear [--profile <name>] <--all | fields> --dry-run --json`. Show the
     resulting defaults or cleared fields and ask for confirmation before running without `--dry-run`.
   - **Sign out or remove a profile**: always preview first with
     `<runner> auth logout [--profile <name> | --all] [--no-revoke] --dry-run --json` or
     `<runner> auth remove --profile <name> [--no-revoke] --no-input --dry-run --json`. Show any
     affected sign-in tokens, upload defaults, per-profile clients, saved progress counts, and the
     next active profile, then require explicit user confirmation before executing live (`--force`
     for `auth remove`).

6. **Hand off to the next workflow**:
   - To draft and validate `video.json` locally, hand off to [ytup-prepare](../ytup-prepare/SKILL.md).
   - To upload a prepared video, hand off to [ytup-upload](../ytup-upload/SKILL.md).
   - To edit an uploaded video, hand off to [ytup-update](../ytup-update/SKILL.md).

## Safety

- Never read, open, search, print, or modify files inside `~/.ytup`, `%USERPROFILE%/.ytup`, or
  `YTUP_HOME`.
- Never read or display the contents of any `client_secret*.json` file or OAuth token.
- Never execute mutating `auth init`, `auth logout`, `auth remove`, `defaults set`, or
  `defaults clear` commands without first showing a `--dry-run --json` preview and receiving
  explicit user approval.

## Exit Criteria

- The active `ytup` runner is verified.
- Requested OAuth client, profile, or default state is confirmed via `auth status --json`,
  `auth list --json`, or `defaults show --json`.
- No secrets or `~/.ytup` file contents were accessed or exposed.
