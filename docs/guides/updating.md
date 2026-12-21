# Updating uploaded videos

Edit an already-uploaded YouTube video's metadata, localizations, custom thumbnail, captions, playlists, or visibility from the terminal, with a before/after diff and quota estimate before writing.

## Common workflows

Edit a title and tags by video ID or URL (`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/`, or Studio URL):

```bash
ytup update \
  --video-id https://youtu.be/dQw4w9WgXcQ \
  --title "Updated title" \
  --tags dotnet ai
```

Resolve the video ID from a file previously uploaded with `ytup` in the selected profile:

```bash
ytup update \
  --video demo.mp4 \
  --description-file description.md
```

Reuse an upload metadata file (ignores `"video"` when `--video-id` is set and skips unchanged thumbnails and captions), or open the interactive field-selection editor:

```bash
# Reuse an upload metadata file
ytup update --video-id dQw4w9WgXcQ --meta video.json

# Interactive field-selection editor
ytup update --video-id dQw4w9WgXcQ
```

Preview the before/after diff without writing anything (requires sign-in with read permission):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --title "New title" \
  --dry-run
```

Update one localization's title (preserving its description and other languages), or remove a language:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

Replace an existing non-ASR caption track (or add a new one) and update playlist membership:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --caption ko=ko-fixed.srt \
  --playlist PLnew... \
  --remove-playlist PLold...
```

Clear optional fields or cancel a scheduled publish:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --clear-description \
  --clear-tags
```

```bash
ytup update --video-id dQw4w9WgXcQ --privacy private
```

## Key behavior

- **Only specified fields change**: `ytup update` reads the video's current metadata via `videos.list`, merges only the fields you specify (**CLI options > `--meta` JSON > current YouTube values**), sends only the changed parts in a single `videos.update` call (50 units), and exits cleanly (`0`) without writing if nothing differs.
- **Profile defaults are never applied**: `ytup defaults` applies only to `ytup upload`, so editing one field never overwrites an uploaded video's existing settings with profile defaults.
- **Reusing `--meta` JSON**:
  - When `--video-id` is set, the file's `"video"` property is ignored (even if that local video file no longer exists).
  - When neither `--video-id` nor `--video` is passed on the command line, `ytup` uses `--meta`'s `"video"` property to look up the saved video ID in the selected profile's upload state.
  - Thumbnails and captions from `--meta` whose fingerprints match saved upload state are skipped automatically. Pass `--force-thumbnail`, or pass `--thumbnail` or `--caption` on the command line, to force re-uploading.
  - Setting `"description": ""` or `"tags": []` in `--meta` (or passing `--clear-description` / `--clear-tags`) clears those fields on update.
- **Localizations merge by language**: updating an existing language's title preserves its description on YouTube (and vice versa) while leaving other languages intact. Adding a new language requires both a title and a description. `--remove-localization <lang>` deletes individual languages, including removing the last non-default localization. See [Localized titles and descriptions](localizations.md).
- **Captions and playlists**:
  - `--caption lang=file` replaces a matching uploaded caption track via `captions.update` (450 units, **20 MiB limit**), or adds a new track via `captions.insert` (400 units, 100 MiB limit). Automatic speech recognition (ASR) caption tracks are ignored and never replaced.
  - `--playlist` checks current membership first (`playlistItems.list`) and adds the video only to playlists it isn't already in (50 units each). `--remove-playlist` removes matching items via `playlistItems.delete` (50 units each).
- **Channel mismatch warning**: if the target video belongs to a different YouTube channel than the selected profile's signed-in channel, `ytup` prints a warning (and sets `channelMismatch: true` in `--json` output) because YouTube typically rejects writes with HTTP 403. Switch profiles or pass `--profile <name>` before applying.
- **Cancelling a schedule**: passing `--privacy private` (or `unlisted`/`public`) without `--publish-at` cancels an existing publish schedule; omitting visibility options preserves it.
- **Least-privilege permissions**:
  - `--dry-run` requires only `youtube.readonly` (plus `youtube.force-ssl` only when captions are inspected).
  - Thumbnail-only updates require `youtube.readonly` and `youtube.upload`.
  - Metadata, localization, caption, and playlist writes require `youtube.force-ssl`.

See [Commands and options](../reference/commands.md#update-command) for the full `update` option table, and [YouTube API limits and quota](../reference/limits-and-quota.md) for quota costs and YouTube constraints (such as Title Test & Compare locks).
