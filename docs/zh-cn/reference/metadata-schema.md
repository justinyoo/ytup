# JSON 元数据与架构

`ytup` 视频与播放列表 JSON 元数据格式、VS Code 架构自动补全、路径解析及值合并优先级的完整参考。

## 元数据文件示例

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

存储库中的 [`samples/video.json`](../../../samples/video.json) 提供了完整可用的示例，包含一段 10 秒测试视频、英文与韩文简介、韩语本地化元数据、缩略图和字幕。上传前可在本地验证任意元数据文件：

```bash
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
```

## 架构字段

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `$schema` | `string` | 可选，用于编辑器自动补全和验证的 JSON Schema URL 或相对路径。 |
| `video` | `string` | 视频文件路径。若通过 `--video` 或交互提示提供，则在 JSON 中可选；执行 `ytup update` 且设置了 `--video-id` 时会被忽略。 |
| `title` | `string` | 视频标题（1–100 个字符，不能包含 `<` 或 `>`）。 |
| `description` | `string` | 内联简介文本（至多 5,000 个字符，不能包含 `<` 或 `>`）。与 `descriptionFile` 互斥。 |
| `descriptionFile` | `string` | `.txt` 或 `.md` 简介文件路径（至多 64 KB）。与 `description` 互斥。 |
| `tags` | `string[]` | 标签列表（按 YouTube 规则计算的合并总长度至多 500 个字符）。 |
| `category` | `string` | 数字类别 ID（如 `"28"`）或常用类别名（如 `"Science & Technology"`）。 |
| `language` | `string` | BCP-47 语言代码（如 `"en"`、`"ko"`、`"en-US"`）。同时设置 `snippet.defaultLanguage` 和 `snippet.defaultAudioLanguage`。设置了 `localizations` 时必填。 |
| `localizations` | `object` | 以唯一 BCP-47 语言代码为键的映射，值为 `{ "title": string, "description"?: string, "descriptionFile"?: string }`。每个条目都必须提供 `title`，以及 `description` 或 `descriptionFile` 之一。 |
| `thumbnail` | `string` | 自定义 `.jpg`、`.jpeg` 或 `.png` 缩略图路径。 |
| `captions` | `object[]` | 由 `{ "lang": string, "file": string, "name"?: string }` 组成的字幕轨道数组。 |
| `playlist` | `string` | 播放列表 ID 或包含 `list=` 的 URL。 |
| `selfDeclaredMadeForKids` | `boolean` | 设置 `status.selfDeclaredMadeForKids`。未设置时不发送。 |
| `containsSyntheticMedia` | `boolean` | 设置 `status.containsSyntheticMedia`。未设置时不发送。 |
| `embeddable` | `boolean` | 设置 `status.embeddable`。未设置时不发送。 |
| `publicStatsViewable` | `boolean` | 设置 `status.publicStatsViewable`。未设置时不发送。 |
| `license` | `string` | `"youtube"` 或 `"creativeCommon"`。未设置时不发送。 |
| `publish` | `object` | `{ "privacy"?: "private" \| "unlisted" \| "public", "at"?: string }`。省略时 `upload` 会将视频保持为 `private`。 |

## 解析与路径解析

- **严格属性检查**：未知属性会直接报错（退出代码 `2`），可立即捕获诸如 `"titel"` 之类的拼写错误。
- **注释与尾随逗号**：支持 JSONC 注释（`//`、`/* ... */`）和尾随逗号。
- **本地化键安全性**：解析阶段会直接拒绝重复的 `localizations` 键（包括仅大小写不同的键）以及 `null` 本地化条目，绝不静默覆盖先前的值。
- **相对路径解析**：JSON 元数据文件内部的相对路径（`video`、`descriptionFile`、`localizations.<lang>.descriptionFile`、`thumbnail`、`captions[].file`）相对于**该 JSON 文件所在的目录**解析；通过命令行传入或在交互提示中输入的相对路径相对于**当前工作目录**解析。
- **文件大小与安全**：元数据文件大小上限为 1 MB，并通过 [`InputFileGuard`](../architecture/security.md#输入文件) 打开。

## 值合并优先级

### 在 `ytup upload` 期间

各来源按以下精确顺序逐字段合并：

**命令行选项 > JSON 元数据（`--meta`） > 交互式提示 > 配置文件上传默认值（`ytup defaults`） > 内置默认值（`privacy: private`）**

- `description` 与 `descriptionFile` 视为同一个字段：`--description` 会覆盖 JSON 或配置文件默认值中的 `descriptionFile`，反之亦然。
- `localizations` 按语言不区分大小写合并，且在同一语言内逐字段合并 `title` 和 `description`/`descriptionFile`——因此 `--localized-title` 会覆盖 JSON 条目中的标题，同时保留其 `descriptionFile`。
- `--caption` 条目会替换 JSON 中同语言的轨道，并保留其他所有轨道。
- `--privacy` 或 `--publish-at` 会整体替换整个 `publish` 设置，而不会将 `--privacy private` 与 JSON 中的定时发布混用。
- 在所有来源中均未设置的可选字段不会包含在 API 请求载荷中，从而由 YouTube 应用其默认行为。

### 在 `ytup update` 期间

**命令行选项 > JSON 元数据（`--meta`） > 当前 YouTube 值**（未传入任何编辑标志时，为**交互式字段选择 > 当前 YouTube 值**）。

- 配置文件上传默认值（`ytup defaults`）**绝不会**在 `ytup update` 期间生效。
- 在 `--meta` 中设置 `"description": ""` 或 `"tags": []` 会清空 YouTube 上对应的字段。

### 在 `ytup playlist create` 和 `ytup playlist update` 期间

- **`playlist create`**：**命令行选项 > JSON 元数据（`--meta`） > 交互式提示 > 内置默认值（`privacy: private`）**。
- **`playlist update`**：**命令行选项 > JSON 元数据（`--meta`） > 当前 YouTube 值**。在 `--meta` 中设置 `"description": ""` 或 `"language": ""` 会清空 YouTube 上对应的字段（仅当不再剩余任何本地化条目时才允许清空 `language`）。
- `description`/`descriptionFile` 和 `localizations` 遵循与 `upload` 及 `update` 相同的逐字段合并规则。配置文件上传默认值（`ytup defaults`）绝不会应用于 `ytup playlist` 命令。

## 播放列表元数据 JSON（`--meta`）

播放列表命令（`ytup playlist create` 和 `ytup playlist update`）使用专用 JSON Schema（[`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json)），与 YouTube 的播放列表规则保持一致（150 字符标题上限、可选的本地化简介，以及不包含已弃用的 `tags`）：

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

存储库中的 [`samples/playlist.json`](../../../samples/playlist.json) 提供了可直接使用的示例夹具。无需连接 YouTube 即可在本地验证并预览：

```bash
ytup validate --playlist samples/playlist.json
ytup playlist create --meta samples/playlist.json --dry-run
```

| 字段 | 类型 | 说明 |
| --- | --- | --- |
| `$schema` | `string` | 可选，用于编辑器自动补全和验证的 JSON Schema URL 或相对路径。 |
| `title` | `string` | 播放列表标题（1–150 个字符，不能包含 `<`、`>` 或 `U+2028`）。执行 `playlist create` 时必填。 |
| `description` | `string` | 内联简介文本（至多 5,000 个字符，不能包含 `<` 或 `>`）。与 `descriptionFile` 互斥。在 `playlist update` 中设为 `""` 可清空简介。 |
| `descriptionFile` | `string` | `.txt` 或 `.md` 简介文件路径（至多 64 KB），相对于该 JSON 文件所在的目录解析。与 `description` 互斥。 |
| `privacy` | `string` | `"private"`（创建时默认）、`"unlisted"` 或 `"public"`。 |
| `language` | `string` | BCP-47 语言代码（`snippet.defaultLanguage`）。设置了 `localizations` 时必填。当不再剩余任何本地化条目时，在 `playlist update` 中设为 `""` 可清空默认语言。 |
| `localizations` | `object` | 以唯一 BCP-47 语言代码为键的映射，值为 `{ "title": string, "description"?: string, "descriptionFile"?: string }`。每个条目都必须提供 `title`；`description` 与 `descriptionFile` 均为可选且二者互斥。 |

## 使用或生成 JSON Schema

这些 JSON Schema 直接通过 `System.Text.Json.Schema.JsonSchemaExporter` 从 C# `VideoMetadata` 和 `PlaylistMetadata` 记录类型生成，并提交为 [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) 和 [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json)（如果任一提交的文件与对应模型发生漂移，自动化测试将会失败）。

无需先生成本地文件即可获得编辑器自动补全：将 `"$schema"` 指向对应的托管文档 URL（`https://justinyoo.github.io/ytup/schemas/ytup.schema.json` 或 `https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json`）或 GitHub 原始文件 URL。

如需离线编辑或确保与当前安装的 `ytup` 版本完全匹配，可在本地生成副本：

```bash
ytup schema --output ytup.schema.json
ytup schema --playlist --output ytup-playlist.schema.json
```
