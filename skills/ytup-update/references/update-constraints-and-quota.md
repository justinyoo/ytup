# YouTube update constraints, quota, scopes, and API quirks

## Key behavior differences from `ytup upload`

- **Profile upload defaults are NEVER applied**: `ytup defaults` applies only to `ytup upload`, so editing one field never overwrites existing video values with profile defaults.
- **Only changed parts are sent**: `ytup update` reads current values via `videos.list`, merges only requested fields, sends changed parts in a single `videos.update`, and exits cleanly with `isNoOp: true` when nothing differs.
- **Target resolution**: pass `--video-id <id-or-url>` (11-character ID, `youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/`, or Studio URL) or `--video <file>` (resolves video ID from saved upload progress in the selected `--profile`).
- **Reusing `--meta video.json`**:
  - When `--video-id` is set, the file's `"video"` property is ignored (even if the local video file no longer exists).
  - Thumbnails and captions from `--meta` whose fingerprints match saved upload state are skipped automatically; pass `--force-thumbnail` or specify `--thumbnail`/`--caption` on the CLI to force re-uploading.
  - Setting `"description": ""` or `"tags": []` in `--meta` (or passing `--clear-description` / `--clear-tags`) clears those fields.
- **Localizations merge by language**: updating a language's title preserves its description on YouTube (and vice versa) while leaving other languages intact. Adding a new language requires both title and description. `--remove-localization <lang>` removes a language (including clearing the last non-default localization).

## Quota and least-privilege scopes

| Operation | API call | Quota units | Required scope |
| --- | --- | --- | --- |
| Read current video (`--dry-run` Phase 1) | `videos.list` | 1 | `youtube.readonly` |
| Inspect captions (when updating captions) | `captions.list` | 50 | `youtube.force-ssl` |
| Inspect playlist membership | `playlistItems.list` | 1 per playlist | `youtube.readonly` |
| Update metadata, localizations, or visibility | `videos.update` | 50 | `youtube.force-ssl` |
| Update custom thumbnail | `thumbnails.set` | 50 | `youtube.upload` |
| Add new caption track (max 100 MiB) | `captions.insert` | 400 | `youtube.force-ssl` |
| Replace existing non-ASR caption track (**max 20 MiB**) | `captions.update` | 450 | `youtube.force-ssl` |
| Add or remove playlist item | `playlistItems.insert` / `playlistItems.delete` | 50 each | `youtube.force-ssl` |

Note: `update --dry-run` requires an active sign-in (at least `youtube.readonly`, plus `youtube.force-ssl` if captions are inspected) because it reads current YouTube values to build the diff.

## API constraints and YouTube quirks to warn about

- **Automatic (ASR) captions cannot be replaced**: `--caption lang=file` replaces only uploaded non-ASR tracks; ASR tracks are never overwritten.
- **20 MiB limit on `captions.update`**: replacing an existing caption track enforces a 20 MiB limit (new `captions.insert` allows up to 100 MiB).
- **Channel mismatch (`channelMismatch: true`)**: if the signed-in profile's channel differs from the video's channel, YouTube typically rejects writes with 403. Switch `--profile` before applying.
- **Test & Compare title locks**: YouTube locks titles on videos with an active Title/Thumbnail Test & Compare experiment; `videos.update` fails until the experiment ends in YouTube Studio.
- **Forced-private and unverified OAuth app errors**: YouTube can lock videos uploaded by unverified OAuth apps created after July 2020 to private; changing visibility fails until the restriction is resolved in Google Cloud or YouTube Studio.
- **Canceling a schedule**: setting `--privacy private` (or `unlisted`/`public`) without `--publish-at` cancels an existing scheduled release.
- **Unsupported by public YouTube Data API v3 (use desktop YouTube Studio instead)**: replacing the video media file, end screens, cards, dubbed (multi-language) audio tracks, per-language thumbnails, and per-language tags.
