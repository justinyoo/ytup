# JSON metadata and schema

Reference for the `ytup` video and playlist JSON metadata formats, VS Code schema completion, path resolution, and value merge precedence.

## Example metadata file

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "video": "demo.mp4",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    }
  },
  "thumbnail": "thumb.png",
  "captions": [
    { "lang": "en", "file": "en.srt", "name": "English" }
  ],
  "playlist": "PL...",
  "selfDeclaredMadeForKids": false,
  "containsSyntheticMedia": false,
  "publish": {
    "privacy": "public",
    "at": "2028-01-15T09:00:00+09:00"
  }
}
```

A complete working sample—including a 10-second test video, English and Korean descriptions, Korean localization, thumbnail, and captions—is committed in [`samples/video.json`](../../samples/video.json). Validate any file locally before uploading:

```bash
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
```

## Schema fields

| Field | Type | Description |
| --- | --- | --- |
| `$schema` | `string` | Optional JSON Schema URL or relative path for editor completion and validation. |
| `video` | `string` | Path to the video file. Optional in JSON if supplied via `--video` or prompt; ignored by `ytup update` when `--video-id` is set. |
| `title` | `string` | Video title (1–100 characters, no `<` or `>`). |
| `description` | `string` | Inline description text (at most 5,000 characters, no `<` or `>`). Mutually exclusive with `descriptionFile`. |
| `descriptionFile` | `string` | Path to a `.txt` or `.md` description file (at most 64 KB). Mutually exclusive with `description`. |
| `tags` | `string[]` | Tag list (combined YouTube length at most 500 characters). |
| `category` | `string` | Numeric category ID (such as `"28"`) or well-known name (such as `"Science & Technology"`). |
| `language` | `string` | BCP-47 language code (such as `"en"`, `"ko"`, `"en-US"`). Sets both `snippet.defaultLanguage` and `snippet.defaultAudioLanguage`. Required when `localizations` is set. |
| `localizations` | `object` | Map of unique BCP-47 language codes to `{ "title": string, "description"?: string, "descriptionFile"?: string }`. Every entry requires `title` and one of `description` or `descriptionFile`. |
| `thumbnail` | `string` | Path to a custom `.jpg`, `.jpeg`, or `.png` thumbnail. |
| `captions` | `object[]` | Array of `{ "lang": string, "file": string, "name"?: string }` caption tracks. |
| `playlist` | `string` | Playlist ID or URL containing `list=`. |
| `selfDeclaredMadeForKids` | `boolean` | Sets `status.selfDeclaredMadeForKids`. Omitted unless set. |
| `containsSyntheticMedia` | `boolean` | Sets `status.containsSyntheticMedia`. Omitted unless set. |
| `embeddable` | `boolean` | Sets `status.embeddable`. Omitted unless set. |
| `publicStatsViewable` | `boolean` | Sets `status.publicStatsViewable`. Omitted unless set. |
| `license` | `string` | `"youtube"` or `"creativeCommon"`. Omitted unless set. |
| `publish` | `object` | `{ "privacy"?: "private" \| "unlisted" \| "public", "at"?: string }`. Without it, `upload` keeps the video `private`. |

## Parsing and path resolution

- **Strict property checking**: unknown properties are errors (exit code `2`), catching typos such as `"titel"` immediately.
- **Comments and trailing commas**: JSONC comments (`//`, `/* ... */`) and trailing commas are allowed.
- **Localization key safety**: duplicate `localizations` keys—including keys differing only in case—and `null` localization entries are rejected during parsing rather than silently overwriting earlier values.
- **Relative path resolution**: relative paths inside a JSON metadata file (`video`, `descriptionFile`, `localizations.<lang>.descriptionFile`, `thumbnail`, `captions[].file`) resolve against the **folder containing the JSON file**. Relative paths passed on the command line or entered at prompts resolve against the **current working directory**.
- **File size and security**: metadata files are capped at 1 MB and opened through [`InputFileGuard`](../architecture/security.md#input-files).

## Value merge precedence

### During `ytup upload`

Values merge field by field in this exact order:

**CLI options > JSON metadata (`--meta`) > interactive prompts > profile upload defaults (`ytup defaults`) > built-in defaults (`privacy: private`)**

- `description` and `descriptionFile` count as one field: `--description` overrides a JSON or profile-default `descriptionFile` (and vice versa).
- `localizations` merges case-insensitively by language and, within a language, merges `title` and `description`/`descriptionFile` field by field—so `--localized-title` overrides a JSON entry's title while keeping its `descriptionFile`.
- `--caption` entries replace JSON entries for the same language and keep all other tracks.
- `--privacy` or `--publish-at` replaces the entire `publish` setting as a whole rather than mixing `--privacy private` with a JSON schedule.
- Every optional field left unset across all sources is omitted from the API payload so YouTube applies its own defaults.

### During `ytup update`

**CLI options > JSON metadata (`--meta`) > current YouTube values** (or **interactive field selection > current YouTube values** when no edit flags are passed).

- Profile upload defaults (`ytup defaults`) are **never** applied during `ytup update`.
- Setting `"description": ""` or `"tags": []` in `--meta` clears those fields on YouTube.

### During `ytup playlist create` and `ytup playlist update`

- **`playlist create`**: **CLI options > JSON metadata (`--meta`) > interactive prompts > built-in defaults (`privacy: private`)**.
- **`playlist update`**: **CLI options > JSON metadata (`--meta`) > current YouTube values**. Setting `"description": ""` or `"language": ""` in `--meta` clears those fields on YouTube (clearing `language` is allowed only when no localizations remain).
- `description`/`descriptionFile` and `localizations` follow the same field-by-field merge rules as `upload` and `update`. Profile upload defaults (`ytup defaults`) are never applied to `ytup playlist` commands.

## Playlist metadata JSON (`--meta`)

Playlist commands (`ytup playlist create` and `ytup playlist update`) use a dedicated JSON Schema ([`schemas/ytup-playlist.schema.json`](../../schemas/ytup-playlist.schema.json)) that matches YouTube's playlist rules (150-character titles, optional localized descriptions, and no deprecated `tags`):

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json",
  "title": "Sample Playlist",
  "descriptionFile": "description.md",
  "privacy": "private",
  "language": "en",
  "localizations": {
    "ko": {
      "title": "샘플 재생목록",
      "descriptionFile": "description-ko.md"
    }
  }
}
```

A working fixture is committed in [`samples/playlist.json`](../../samples/playlist.json). Validate and preview locally without contacting YouTube:

```bash
ytup validate --playlist samples/playlist.json
ytup playlist create --meta samples/playlist.json --dry-run
```

| Field | Type | Description |
| --- | --- | --- |
| `$schema` | `string` | Optional JSON Schema URL or relative path for editor completion and validation. |
| `title` | `string` | Playlist title (1–150 characters, no `<`, `>`, or `U+2028`). Required on `playlist create`. |
| `description` | `string` | Inline description (at most 5,000 characters, no `<` or `>`). Mutually exclusive with `descriptionFile`. Set to `""` on `playlist update` to clear. |
| `descriptionFile` | `string` | Path to a `.txt` or `.md` description file (at most 64 KB), resolved relative to the JSON file's folder. Mutually exclusive with `description`. |
| `privacy` | `string` | `"private"` (default on create), `"unlisted"`, or `"public"`. |
| `language` | `string` | BCP-47 language code (`snippet.defaultLanguage`). Required when `localizations` is set. Set to `""` on `playlist update` to clear when no localizations remain. |
| `localizations` | `object` | Map of unique BCP-47 language codes to `{ "title": string, "description"?: string, "descriptionFile"?: string }`. Every entry requires `title`; `description` and `descriptionFile` are optional and mutually exclusive. |

## Using or generating the JSON Schema

The schemas are generated directly from the C# `VideoMetadata` and `PlaylistMetadata` records via `System.Text.Json.Schema.JsonSchemaExporter` and committed as [`schemas/ytup.schema.json`](../../schemas/ytup.schema.json) and [`schemas/ytup-playlist.schema.json`](../../schemas/ytup-playlist.schema.json) (tests fail if either committed file drifts from its model).

For editor completion without generating a local file first, point `"$schema"` to the hosted documentation URLs (`https://justinyoo.github.io/ytup/schemas/ytup.schema.json` or `https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json`) or the raw GitHub URLs.

For offline editing or to match your exact installed version of `ytup`, generate local copies:

```bash
ytup schema --output ytup.schema.json
ytup schema --playlist --output ytup-playlist.schema.json
```
