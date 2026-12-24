# Managing playlists

List, inspect, create, and update YouTube playlists—or view, add, remove, and reorder their videos—from the terminal. Every write previews a before/after diff and quota estimate and uses least-privilege OAuth scopes.

> [!NOTE]
> `ytup` intentionally does **not** include playlist deletion (`playlists.delete`). Like `upload` and `update`, destructive deletion stays in YouTube Studio. (`ytup playlist remove` only detaches a video entry from a playlist and never deletes the video or the playlist.)

## Listing and inspecting playlists

List playlists owned by the signed-in channel (`youtube.readonly`, 1 quota unit per page of 50):

```bash
ytup playlist list
ytup playlist list --privacy public --limit 10
ytup playlist list --json
```

Inspect a playlist's metadata, localizations, and video items by playlist ID, `youtube.com/playlist?list=...`, or YouTube Studio URL (`--limit` requires `--items`):

```bash
ytup playlist show --playlist-id PL1234567890abcd

ytup playlist show \
  --playlist-id https://www.youtube.com/playlist?list=PL1234567890abcd \
  --items \
  --limit 25
```

Each item row shows its **1-based position** (`#`), title, video ID, privacy, and playlist item ID (`Item ID`, useful when disambiguating duplicate entries with `playlist remove --item-id` or `playlist move --item-id`).

## Creating a playlist

Create a playlist interactively with guided prompts for title, optional description, privacy, and optional localizations:

```bash
ytup playlist create
```

Or pass options directly and preview locally with `--dry-run` first (zero network calls and zero writes to `~/.ytup`):

```bash
ytup playlist create \
  --title ".NET Deep Dives" \
  --description-file playlist-desc.md \
  --privacy unlisted \
  --language en \
  --localized-title "ko=.NET 딥다이브" \
  --localized-description "ko=.NET 심화 영상 모음입니다." \
  --dry-run
```

Omit `--dry-run` to confirm interactively, or replace it with `--yes` to skip confirmation (required with `--no-input` or `--json`). Creating a playlist calls `playlists.insert` (50 units, `youtube.force-ssl`). Omitting `--privacy` defaults to `private`.

You can also store playlist metadata in a schema-validated JSON file (see [`samples/playlist.json`](../../samples/playlist.json) and [JSON metadata and schema](../reference/metadata-schema.md#playlist-metadata-json---meta)) and pass `--meta` to `playlist create` or `playlist update`. CLI flags override JSON values:

```bash
ytup validate --playlist playlist.json

ytup playlist create \
  --meta playlist.json \
  --dry-run

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --meta playlist.json \
  --dry-run
```

## Updating playlist metadata

`ytup playlist update` reads the current playlist state (`playlists.list`, 1 unit, `youtube.readonly`), displays a before/after diff, and applies changes in a single `playlists.update` call (50 units, `youtube.force-ssl`):

```bash
# Preview changes without writing
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --title ".NET Deep Dives (2026)" \
  --privacy public \
  --dry-run

# Interactive field-selection editor
ytup playlist update --playlist-id PL1234567890abcd
```

Clear optional fields (`--clear-description`, or `--clear-language` when no localizations remain) or merge and remove localizations:

```bash
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --clear-description

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --localized-title "ja=.NET ディープダイブ" \
  --remove-localization ko
```

- **Untouched fields are preserved automatically**: YouTube's `playlists.update` clears `description`, `defaultLanguage`, and `localizations` whenever they are omitted from the request (even if `localizations` is omitted from `part`). `ytup` always reads the live playlist first and re-sends untouched fields so editing a title or privacy never wipes existing descriptions or translations.
- **No-op detection**: if requested values already match YouTube, `ytup` exits with code `0` without spending write quota.
- **Channel mismatch warning**: if the playlist belongs to a different channel than the active profile, `ytup` warns (and sets `channelMismatch: true` in `--json`) before attempting writes.

## Managing videos inside a playlist

Custom `--position` values on `add` and `move` are **1-based** (`1` = first video) and take effect only when the playlist's **Ordering** is set to **Manual** in YouTube Studio.

Add one or more videos (`playlistItems.insert`, 50 units per added video). Videos already in the playlist are skipped by default; pass `--allow-duplicates` to insert another copy. When `--position` is passed with multiple videos, they are inserted sequentially starting at that position:

```bash
ytup playlist add \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ https://youtu.be/abcDEF123_- \
  --position 1 \
  --dry-run
```

Remove videos by `--video-id` (removes all occurrences of that video in the playlist) or by a specific `--item-id` from `playlist show --items`:

```bash
ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ \
  --dry-run

ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --item-id UEx1234567890 \
  --yes --no-input
```

Move a video to a new **1-based** position (`playlistItems.update`, 50 units; sends `part=snippet` only so any existing item note is preserved):

```bash
ytup playlist move \
  --playlist-id PL1234567890abcd \
  --video-id abcDEF123_- \
  --position 1 \
  --dry-run
```

If the same video appears multiple times in the playlist, `playlist move` lists the matching positions and item IDs and asks you to pass `--item-id <id>`.

## Key constraints

- **1-based positions**: `playlist show --items`, `playlist add --position`, and `playlist move --position` all use 1-based positions (`1` = first video). `ytup` converts them to YouTube's 0-based `snippet.position` internally.
- **Manual ordering required for positions**: YouTube applies `--position` on `add` and `move` only when the playlist's **Ordering** is set to **Manual** in YouTube Studio.
- **Playlist title limit**: 1 to **150 characters** (compared to 100 for videos), without `<`, `>`, or the Unicode line separator (`U+2028`).
- **Playlist keyword tags**: deprecated and no longer supported by YouTube Data API v3, so `ytup` does not expose a `--tags` flag on `playlist`.
- **Standard user playlists only**: YouTube allows `playlists.update` only on standard user playlists (`PL` prefix) and legacy favorites (`FL` prefix); updating or removing items from system playlists fails with `playlistOperationUnsupported`.

See [Commands and options](../reference/commands.md#playlist-commands) for every `playlist` subcommand and flag, and [YouTube API limits and quota](../reference/limits-and-quota.md) for validation rules and quota costs.
