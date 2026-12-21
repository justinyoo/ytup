# YouTube API limits and quota

Single reference for all local validation rules enforced by `ytup`, YouTube Data API v3 quota and OAuth scope costs, platform quirks, and unsupported features.

## Local validation rules

`ytup validate`, `ytup upload`, and `ytup upload --dry-run` run these checks before spending any API quota (`ytup update` applies the same field constraints to edited fields):

| Field | Hard rule (Error) | Warnings and notes |
| --- | --- | --- |
| `video` | Required on `upload`. File exists, allowed video extension, at most **256 GB**. | Warning in `validate` if omitted (can be passed via `--video`). |
| `title` | Required on `upload`. **1 to 100 characters**, no `<` or `>`. | |
| `description` / `descriptionFile` | At most **5,000 characters** (Unicode code points), no `<` or `>`. `.txt` or `.md` file at most **64 KB**. Mutually exclusive in one source. | Warning above **5,000 UTF-8 bytes** (~1,666 Korean/Japanese/Chinese characters). See [Description limit note](#youtube-api-quirks). |
| `tags` | Combined length at most **500 characters** using YouTube's formula: commas between tags count (+1 each), and any tag containing a space counts +2 for quotes. No `<`, `>`, or `,` inside a tag. | Warnings for tags YouTube accepts but **silently drops**: longer than **100 characters**, single ASCII or Latin-1 character (such as `a`), or duplicates (case-insensitive duplicates may also be dropped). |
| `thumbnail` | `.jpg`, `.jpeg`, or `.png` with a valid JPEG or PNG file signature; at most **50 MB**, or **2 MB** when category is Movies (`30`). | Requires a [verified YouTube channel](https://www.youtube.com/verify). |
| `captions` | Valid BCP-47 `lang`; extension in `.srt`, `.vtt`, `.sbv`, `.sub`, `.ttml`, `.dfxp`, `.scc`, `.smi`, `.sami`, `.stl`, `.cap`; at most **100 MiB** (`captions.insert`) or **20 MiB** (`captions.update`); unique `(lang, name)` pair; optional `name` at most **150 characters**. | `captions.update` cannot replace automatic (ASR) tracks. |
| `category` | Numeric ID (such as `"28"`) or well-known category name (such as `"Science & Technology"`). | Optional; YouTube default applies if unset. |
| `language` | BCP-47 pattern (`^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$`), such as `ko` or `en-US`. Required when `localizations` is non-empty. | Error on `upload`, warning on `validate` (since `--language` or `ytup defaults` can supply it). |
| `localizations` | Unique BCP-47 keys (compared case-insensitively), each differing from `language`. Every entry requires `title` (1–100 chars, no `<>`) and either `description` or `descriptionFile` (not both; 1–5,000 chars, not whitespace-only, no `<>`). | Each localized description also warns above 5,000 UTF-8 bytes. Sent in the same `videos.insert` call (0 extra quota). |
| `playlist` | Valid playlist ID shape, or a URL with a `list` query parameter. | |
| `publish.at` | Must be in the future (ISO 8601; local time if no offset). `publish.privacy` must be `public` or unset. | YouTube schedules only public releases; sent as UTC RFC 3339 (`Z`). |
| Metadata file (`--meta`) | Valid JSON/JSONC, at most **1 MB**, no unknown properties. | Opened through `InputFileGuard`. |

Errors stop the command with exit code `2`. Warnings are displayed before the summary and do not stop an upload or update.

## API calls, scopes, and daily quota

YouTube Data API quota is tracked **per Google Cloud project**:

- **`videos.insert` bucket**: **100 calls/day** by default (separate bucket since June 2026). Including `localizations` in `videos.insert` costs no extra quota.
- **Shared daily bucket**: **10,000 units/day** across all other methods. `ytup` prints the exact quota estimate for planned steps in its summary and `--json` output.

| API call | Scope used | Quota |
| --- | --- | --- |
| `channels.list` | `youtube.readonly` or `youtube.force-ssl` | 1 unit (run once at sign-in to cache channel title and handle) |
| `videos.insert` | `youtube.upload` or `youtube.force-ssl` | Own bucket: 1 of 100 calls/day |
| `videos.list` | `youtube.readonly` or `youtube.force-ssl` | 1 unit |
| `videos.update` | `youtube.force-ssl` | 50 units |
| `thumbnails.set` | `youtube.upload` or `youtube.force-ssl` | 50 units |
| `captions.list` | `youtube.force-ssl` | 50 units |
| `captions.insert` | `youtube.force-ssl` | 400 units |
| `captions.update` | `youtube.force-ssl` | 450 units |
| `playlistItems.list` | `youtube.readonly` or `youtube.force-ssl` | 1 unit |
| `playlistItems.insert` | `youtube.force-ssl` | 50 units |
| `playlistItems.delete` | `youtube.force-ssl` | 50 units |

## YouTube API quirks

- **Description limit (characters vs. UTF-8 bytes)**: Older YouTube Data API documentation (through November 2026) specified 5,000 bytes, while the reference updated December 3, 2026 states 5,000 characters (matching YouTube Help) without recording a behavior change. `ytup` therefore errors above 5,000 characters, warns above 5,000 UTF-8 bytes, and suggests shortening to 5,000 bytes if YouTube returns `invalidDescription`.
- **Silent tag filtering**: YouTube enforces the 500-character combined tag limit before filtering, then silently drops tags longer than 100 characters, single-character ASCII or Latin-1 tags, and duplicates. `ytup` warns about these beforehand.
- **Custom thumbnail limit & verification**: Since September 14, 2026 custom thumbnails can be up to 50 MB (2 MB for the Movies category) and require a verified channel; `ytup` adds an actionable hint if YouTube rejects the thumbnail.
- **Caption replacement limits**: `captions.update` enforces a **20 MiB** media limit (larger files up to 100 MiB fail with HTTP 503) and rejects automatic speech recognition (`ASR`) tracks with HTTP 403. `ytup update` enforces 20 MiB locally and skips ASR tracks.
- **Title Test & Compare lock**: Updating `snippet.title` fails with `UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE` while a Title Test & Compare experiment is active in YouTube Studio; `ytup` translates this error with an actionable hint.
- **Scheduled visibility**: `status.publishAt` is valid only with `privacyStatus: private` and a future UTC timestamp.
- **7-day Testing token expiry**: While your Google OAuth consent screen stays in **Testing**, Google expires refresh tokens after 7 days (`invalid_grant`). `ytup` detects this and prompts you to run `ytup auth login` again.

## Unsupported by the public YouTube Data API v3

The following features have no public YouTube Data API v3 endpoint (checked against discovery revision `20261218` and `Google.Apis.YouTube.v3` 1.79.0.4355) and must be configured in desktop YouTube Studio:

- End screens and cards
- Replacing an uploaded video's media file (`videos.update` does not accept media)
- Dubbed (multi-language) audio tracks
- Per-language thumbnails
- Per-language tags
