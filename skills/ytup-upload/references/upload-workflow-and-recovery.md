# Upload Flow, Quota, Scopes, and Resume Recovery

## Safe Multi-Step Upload Flow

`ytup upload` always executes steps in this exact order and saves progress after every step (isolated per `--profile`):

1. **Upload as private** (`videos.insert`, includes `localizations` at 0 extra quota) — counts as **1 of 100 daily `videos.insert` calls** (`youtube.upload`).
2. **Custom thumbnail** (`thumbnails.set`) — **50 units** (`youtube.upload`). Requires a verified channel (`https://www.youtube.com/verify`).
3. **Captions** (`captions.insert`) — **400 units per track** (`youtube.force-ssl`).
4. **Playlist** (`playlistItems.insert`) — **50 units** (`youtube.force-ssl`).
5. **Publish or schedule** (`videos.list` + `videos.update`) — **51 units** (`youtube.force-ssl`). Only runs after every earlier step succeeds.

Shared daily quota bucket: **10,000 units/day** per Google Cloud project (in addition to 100 `videos.insert` calls/day).

## OAuth Scopes

- `youtube.upload` covers private upload and thumbnail only.
- `youtube.force-ssl` is required for captions, playlists, and publishing (`unlisted`, `public`, or `--publish-at`).
- Check `authorization.missingScopes` in `upload --dry-run --no-input --json`. If non-empty or `authorization.signedIn` is `false`, have the user run `ytup auth login` (with `--profile <name>`) before running the live upload.

## Resuming, `--restart`, and Metadata Changes

- **Resume after failure or Ctrl+C**: fix the underlying cause and re-run the exact same command with `--no-input --yes --json`. Completed steps are skipped and interrupted uploads continue from the saved resumable session.
- **Unverified channel failing at thumbnail step**: the video stays safely **private** on YouTube. Either verify the channel and re-run the same command to resume from the thumbnail step, or remove `--thumbnail` / `thumbnail` to finish remaining steps.
- **Already uploaded (`alreadyUploaded: true`)**: `ytup upload` exits 0 without uploading a duplicate.
- **Changed metadata on an already-uploaded file**: inspect `changedFieldsSinceUpload` and `suggestedUpdateCommand` in the JSON output. `ytup upload` never edits an uploaded video's metadata — hand off to `ytup-update` instead.
- **`--restart`**: ignores saved progress and uploads the file as a **brand-new video** (the earlier video stays on YouTube). Saved progress is discarded only when the live upload starts, so `--restart --dry-run --no-input --json` is safe to preview.
