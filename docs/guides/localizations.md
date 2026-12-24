# Localized titles and descriptions

Publish multilingual titles and descriptions in a single upload with `localizations`, and merge or remove languages later with `ytup update`.

## Required default language

YouTube requires the video's primary language (`language`) to be set whenever `localizations` is non-empty. `language` sets both `snippet.defaultLanguage` and `snippet.defaultAudioLanguage` using a BCP-47 code such as `en`, `ko`, or `en-US`.

- You can supply `language` via `--language`, `"language"` in `--meta` JSON, or `ytup defaults set --language <code>`.
- Omitting `language` when `localizations` is set produces a **warning** in `ytup validate` (because `--language` or profile defaults can supply it later) and an **error** in `ytup upload`.
- Each key under `localizations` must be a unique BCP-47 language code (compared case-insensitively) that differs from `language`.

## Authoring localizations in JSON

Add a `localizations` map to your metadata file. Every language entry requires `title` (1–100 characters) and either `description` or `descriptionFile` (not both; 1–5,000 characters, non-empty):

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    },
    "ja": {
      "title": ".NET で AI アプリを構築する",
      "description": ".NET と YouTube Data API を使ったデモ動画です。"
    }
  }
}
```

- Relative `descriptionFile` paths resolve against the folder containing the JSON file.
- Duplicate language keys (including keys that differ only in case, such as `ko` and `KO`) and `null` entries are rejected during parsing.
- `localizations` are sent in the same `videos.insert` upload request and consume **0 extra quota units**.

## Passing localizations on the command line

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-title "ja=.NET で AI アプリを構築する" \
  --localized-description-file ko=description-ko.md \
  --localized-description "ja=.NET を使った AI アプリのデモです。"
```

- `--localized-title`, `--localized-description`, and `--localized-description-file` can be repeated or passed multiple space-separated `lang=value` pairs.
- CLI flags merge with `--meta` JSON by language (case-insensitively) and, within a language, field by field—so `--localized-title "ko=..."` overrides a JSON entry's Korean title while keeping its `descriptionFile`.
- Do not combine `--localized-description` and `--localized-description-file` for the same language in one command.

## Updating or removing localizations on uploaded videos

Use `ytup update` to add, edit, or remove languages without touching other languages.

Update only the Korean title (keeps the existing Korean description and other languages):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

Add a new language (requires both title and description):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ja=新しいタイトル" \
  --localized-description-file ja=description-ja.md
```

Remove a language (including clearing the last non-default localization):

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

`ytup` merges edits onto the video's current YouTube localizations returned by `videos.list`. When removing the last non-default localization, `ytup` sends a map containing only the default language entry so YouTube clears the removed language rather than ignoring an empty `{}` map.

## Playlist localizations

`ytup playlist create` and `ytup playlist update` support the same `--language`, `--localized-title`, `--localized-description`, and `--localized-description-file` options (as well as the matching JSON fields via `--meta`), and `ytup playlist update` also supports `--remove-localization`:

- Playlist titles (default and localized) allow **1 to 150 characters** without `<`, `>`, or the Unicode line separator (`U+2028`).
- Localized playlist descriptions are **optional** (omitting one stores an empty description).
- `ytup playlist update` always reads the live playlist first and preserves untouched localizations so editing another field never clears existing translations. See [Managing playlists](playlists.md).

## Validation rules and YouTube API limitations

- **Multibyte descriptions**: YouTube's current documentation specifies a 5,000-character limit, while older API documentation stated 5,000 UTF-8 bytes (~1,666 Korean/Japanese/Chinese characters). `ytup` errors above 5,000 characters and warns above 5,000 UTF-8 bytes on both default and localized descriptions.
- **No `<` or `>`**: angle brackets are disallowed in localized titles and descriptions.
- **What the YouTube Data API v3 does not support**: dubbed (multi-language) audio tracks, per-language thumbnails, and per-language tags have no public YouTube Data API v3 endpoints and must be configured in desktop YouTube Studio.

See [YouTube API limits and quota](../reference/limits-and-quota.md) for all limits.
