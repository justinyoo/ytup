# 多语言标题与简介

通过 `localizations` 在单次上传中发布多语言标题与简介，并可在后续使用 `ytup update` 合并或移除语言。

## 必填的默认语言

只要 `localizations` 非空，YouTube 就要求设置视频的主语言（`language`）。`language` 使用 BCP-47 代码（如 `en`、`ko` 或 `en-US`），同时设置 `snippet.defaultLanguage` 和 `snippet.defaultAudioLanguage`。

- 可通过 `--language`、`--meta` JSON 中的 `"language"` 字段，或 `ytup defaults set --language <code>` 提供 `language`。
- 设置了 `localizations` 但省略 `language` 时，`ytup validate` 会发出**警告**（因为后续仍可通过 `--language` 或配置文件默认值补充），而 `ytup upload` 会直接报**错误**。
- `localizations` 下的每个键都必须是唯一的 BCP-47 语言代码（按不区分大小写比较），且不能与 `language` 相同。

## 在 JSON 中编写本地化内容

在元数据文件中添加 `localizations` 映射。每种语言条目都必须包含 `title`（1–100 个字符），以及 `description` 或 `descriptionFile` 之一（二者互斥；1–5,000 个字符，不能为空）：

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

- 相对路径形式的 `descriptionFile` 相对于该 JSON 文件所在的目录解析。
- 解析阶段会拒绝重复的语言键（包括仅大小写不同的键，如 `ko` 和 `KO`）以及 `null` 条目。
- `localizations` 随同一 `videos.insert` 上传请求一并发送，**不额外消耗任何配额单位**。

## 通过命令行传入本地化内容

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

- `--localized-title`、`--localized-description` 和 `--localized-description-file` 既可重复指定，也可使用空格分隔传入多个 `lang=value` 键值对。
- 命令行标志会按语言（不区分大小写）与 `--meta` JSON 合并，且在同一语言内逐字段合并——例如 `--localized-title "ko=..."` 会覆盖 JSON 条目中的韩语标题，同时保留其 `descriptionFile`。
- 不要在同一命令中对同一语言同时传入 `--localized-description` 和 `--localized-description-file`。

## 更新或移除已上传视频的本地化内容

使用 `ytup update` 可在不影响其他语言的前提下新增、编辑或移除语言。

仅更新韩语标题（保留现有韩语简介和其他语言）：

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

新增一种语言（必须同时提供标题和简介）：

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ja=新しいタイトル" \
  --localized-description-file ja=description-ja.md
```

移除一种语言（包括清空最后一个非默认语言本地化）：

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

`ytup` 会将修改合并到 `videos.list` 返回的视频当前 YouTube 本地化映射上。当移除最后一个非默认本地化语言时，`ytup` 会发送仅包含默认语言条目的映射，以确保 YouTube 真正清除该语言而不是忽略空映射 `{}`。

## 播放列表本地化内容

`ytup playlist create` 和 `ytup playlist update` 同样支持 `--language`、`--localized-title`、`--localized-description` 和 `--localized-description-file` 选项（以及通过 `--meta` 传入的对应 JSON 字段）；`ytup playlist update` 还支持 `--remove-localization`：

- 播放列表标题（默认标题及本地化标题）允许 **1 至 150 个字符**，不能包含 `<`、`>` 或 Unicode 行分隔符（`U+2028`）。
- 播放列表的本地化简介为**可选项**（省略时会保存为空简介）。
- `ytup playlist update` 始终先读取线上播放列表并保留未修改的本地化内容，因此编辑其他字段绝不会清空现有译文。详见[管理播放列表](playlists.md)。

## 验证规则与 YouTube API 限制

- **多字节简介**：YouTube 当前文档规定的上限为 5,000 个字符，而早期 API 文档曾写为 5,000 UTF-8 字节（约 1,666 个中文/日文/韩文字符）。因此，`ytup` 对默认简介和本地化简介都在超过 5,000 个字符时报错误，在超过 5,000 UTF-8 字节时发警告。
- **禁止使用 `<` 或 `>`**：本地化标题与简介中不允许出现尖括号。
- **YouTube Data API v3 不支持的功能**：多语言配音音轨、按语言区分的缩略图以及按语言区分的标签目前均无公开的 YouTube Data API v3 端点，必须在桌面版 YouTube Studio 中配置。

全部限制详见[YouTube API 限制与配额](../reference/limits-and-quota.md)。
