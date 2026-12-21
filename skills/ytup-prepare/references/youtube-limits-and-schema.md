# YouTube limits, metadata schema, and validation rules

## JSON Schema reference

Include `$schema` at the top of every `video.json` so editors provide completion and validation:

```json
{
  "$schema": "https://raw.githubusercontent.com/justinyoo/ytup/main/schemas/ytup.schema.json"
}
```

For offline editing or to match the exact installed CLI version, generate a local copy with:

```sh
<runner> schema --output ytup.schema.json
```

Unknown properties are rejected (exit code 2). JSON comments and trailing commas are allowed.
Relative paths inside `video.json` (`video`, `descriptionFile`, `localizations.<lang>.descriptionFile`,
`thumbnail`, `captions[].file`) resolve against the folder containing `video.json`.

## Value merge precedence

Values merge field by field in this exact order:

`CLI options > JSON metadata (--meta) > interactive prompts > profile upload defaults (ytup defaults) > built-in defaults (privacy: private)`

- `description` and `descriptionFile` are mutually exclusive in one source and override each other as a single field across sources.
- `localizations` merges case-insensitively by language, and within a language merges `title` and `description`/`descriptionFile` field by field.
- `--caption` replaces the JSON entry for the same language.
- `--privacy` or `--publish-at` replaces the entire `publish` object.

## YouTube limits enforced by `ytup validate` and `ytup upload --dry-run`

| Field | Hard limit (Error) | Warnings and quirks |
| --- | --- | --- |
| `video` | Required on upload; allowed video extension; max 256 GB. | Warning in `validate` if omitted (can be supplied via `--video`). |
| `title` | 1 to 100 characters; no `<` or `>`. | Keep punchy and clear within 100 characters. |
| `description` / `descriptionFile` | Max 5,000 Unicode characters (code points); no `<` or `>`; `.txt`/`.md` max 64 KB. | Warns above **5,000 UTF-8 bytes** (~1,666 Korean/Japanese/Chinese characters). Shorten if YouTube rejects long multibyte descriptions. |
| `tags` | Combined length max **500 characters** using YouTube's formula: commas between tags count (+1 each), and any tag containing a space adds +2 for quotes. No `<`, `>`, or `,` inside a tag. | Warns on tags YouTube **silently drops**: longer than 100 characters, single ASCII or Latin-1 character (such as `a`), or duplicates (case-insensitive duplicates may also be dropped). |
| `category` | Numeric ID (such as `"28"`) or well-known name (such as `"Science & Technology"`). | Optional; YouTube default applies if unset. |
| `language` | BCP-47 code (`^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$`, such as `en`, `ko`, `en-US`). Sets both `defaultLanguage` and `defaultAudioLanguage`. | Required when `localizations` is non-empty (warning in `validate`, error in `upload` unless set by `--language` or `ytup defaults`). |
| `localizations` | Unique BCP-47 keys (case-insensitive), each different from `language`; every entry requires `title` (1 to 100 characters, no `<>`) and `description` or `descriptionFile` (1 to 5,000 characters, non-empty, no `<>`). | Each localized description also warns over 5,000 UTF-8 bytes. Sent in the same `videos.insert` call (0 extra quota). |
| `thumbnail` | `.jpg`, `.jpeg`, or `.png` with valid JPEG/PNG signature; max 50 MB (or **2 MB** when category is Movies / `30`). | Requires a verified YouTube channel (`https://www.youtube.com/verify`). |
| `captions` | Valid BCP-47 `lang`, allowed extension (`.srt`, `.vtt`, `.sbv`, `.sub`, `.ttml`, `.dfxp`, `.scc`, `.smi`, `.sami`, `.stl`, `.cap`), max 100 MB, unique `(lang, name)` pair; optional `name` max 150 characters. | Each caption track adds 400 quota units and requires `youtube.force-ssl`. |
| `playlist` | Valid playlist ID or URL with `list=` parameter. | Adds 50 quota units and requires `youtube.force-ssl`. |
| `publish` | `privacy`: `private` (default), `unlisted`, or `public`. `at`: future ISO 8601 timestamp (local timezone if offset omitted). | YouTube only schedules **public** releases: when `publish.at` is set, `publish.privacy` must be `public` or omitted. |
| Status flags | `selfDeclaredMadeForKids`, `containsSyntheticMedia`, `embeddable`, `publicStatsViewable` (`bool`); `license` (`youtube` or `creativeCommon`). | Omitted unless explicitly set. |

## Chapter timestamp best practices

When drafting descriptions from scripts or `.srt`/`.vtt` captions:

- Start the first chapter at `00:00` (required by YouTube for chapters to activate).
- Include at least 3 chapters in ascending order, each at least 10 seconds long.
- Never use `<` or `>` characters anywhere in chapter titles or descriptions.
