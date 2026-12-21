# JSON metadata and schema

Reference for the `ytup` JSON metadata format, VS Code schema completion, path resolution, and value merge precedence.

## Example metadata file

```json
{
  "$schema": "https://raw.githubusercontent.com/justinyoo/ytup/main/schemas/ytup.schema.json",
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

## Generating a local JSON Schema

The schema is generated directly from the C# `VideoMetadata` record via `System.Text.Json.Schema.JsonSchemaExporter` and committed as [`schemas/ytup.schema.json`](../../schemas/ytup.schema.json) (a test fails if the committed file drifts from the model).

For editor completion without generating a local file first, point `"$schema"` to the hosted documentation URL (`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`) or the raw GitHub URL (`https://raw.githubusercontent.com/justinyoo/ytup/main/schemas/ytup.schema.json`).

For offline editing or to match your exact installed version of `ytup`, generate a local copy and point `"$schema"` to `"./ytup.schema.json"`:

```bash
ytup schema --output ytup.schema.json
```
