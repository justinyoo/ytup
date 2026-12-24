# YouTube API 限制与配额

汇总 `ytup` 执行的全部本地验证规则、YouTube Data API v3 配额与 OAuth 权限范围消耗、平台特殊行为以及 API 不支持的功能。

## 本地验证规则

`ytup validate`（含 `--playlist`）、`ytup upload`、`ytup upload --dry-run` 和 `ytup playlist` 会在消耗任何 API 配额前执行以下检查（`ytup update` 和 `ytup playlist update` 会对编辑的字段应用相同的字段约束）：

| 字段 | 强制规则（错误） | 警告与说明 |
| --- | --- | --- |
| `video` | `upload` 必填。文件存在、扩展名在允许列表中，且不超过 **256 GB**。 | 在 `validate` 中省略时仅发警告（可通过 `--video` 传入）。 |
| `title` | `upload` 必填。**1 至 100 个字符**，不能包含 `<` 或 `>`。 | |
| `description` / `descriptionFile` | 至多 **5,000 个字符**（Unicode 码位），不能包含 `<` 或 `>`。`.txt` 或 `.md` 文件至多 **64 KB**。同一来源内二者互斥。 | 超过 **5,000 UTF-8 字节**（约 1,666 个中文/日文/韩文字符）时发警告。参见[简介限制说明](#youtube-api-特殊行为)。 |
| `tags` | 按 YouTube 公式计算的合并长度至多 **500 个字符**：标签间逗号各计 +1，包含空格的标签因引号额外计 +2。标签内部不能包含 `<`、`>` 或 `,`。 | 针对 YouTube 接受但会**静默丢弃**的标签发出警告：超过 **100 个字符**、单个 ASCII 或 Latin-1 字符（如 `a`），或重复标签（不区分大小写的重复项也可能被丢弃）。 |
| `thumbnail` | `.jpg`、`.jpeg` 或 `.png`，且具有有效的 JPEG 或 PNG 文件签名；至多 **50 MB**，Movies（`30`）类别至多 **2 MB**。 | 需要[已验证的 YouTube 频道](https://www.youtube.com/verify)。 |
| `captions` | 有效的 BCP-47 `lang`；扩展名须为 `.srt`、`.vtt`、`.sbv`、`.sub`、`.ttml`、`.dfxp`、`.scc`、`.smi`、`.sami`、`.stl` 或 `.cap`；至多 **100 MiB**（`captions.insert`）或 **20 MiB**（`captions.update`）；`(lang, name)` 组合唯一；可选 `name` 至多 **150 个字符**。 | `captions.update` 不能替换自动语音识别（ASR）轨道。 |
| `category` | 数字 ID（如 `"28"`）或常用类别名（如 `"Science & Technology"`）。 | 可选；未设置时使用 YouTube 默认值。 |
| `language` | BCP-47 格式（`^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$`），例如 `ko` 或 `en-US`。当 `localizations` 非空时必填。 | `upload` 时报错误，`validate` 时发警告（因为可通过 `--language` 或 `ytup defaults` 提供）。 |
| `localizations` | 唯一的 BCP-47 键（不区分大小写比较），且每个键都与 `language` 不同。每个条目都必须有 `title`（1–100 字符，不含 `<>`），以及 `description` 或 `descriptionFile` 之一（二者互斥；1–5,000 字符，不能仅为空白，不含 `<>`）。 | 每个本地化简介超过 5,000 UTF-8 字节时同样发出警告。随同一 `videos.insert` 调用发送（0 额外配额）。 |
| `playlist` | 有效的播放列表 ID 格式、带有 `list` 查询参数的 URL，或 Studio 播放列表 URL（`studio.youtube.com/playlist/<id>/...`）。 | |
| 播放列表 `title`（`ytup playlist`） | `playlist create` 必填。**1 至 150 个字符**，不能包含 `<`、`>` 或 Unicode 行分隔符（`U+2028`）。 | 适用于默认标题和本地化播放列表标题。 |
| 播放列表 `localizations`（`ytup playlist`） | 唯一的 BCP-47 键（不区分大小写比较），且每个键都与 `language` 不同。每个条目都必须有 `title`（1–150 字符）；`description` / `descriptionFile` 可选（0–5,000 字符，不含 `<>`）。 | 非空时必须设置 `language`（`snippet.defaultLanguage`）。每个本地化简介超过 5,000 UTF-8 字节时同样发出警告。 |
| 播放列表 `--position`（`add` / `move`） | **从 1 开始**的整数（`1` 或更大；`1` 表示第一个视频）。在 `move` 中不能超过当前列表项总数。 | 在 `add` 中若位置超过当前列表项总数 + 1 会发出警告。需要在 YouTube Studio 中设为手动排序（Manual）。 |
| `publish.at` | 必须是将来的时间（ISO 8601；无偏移时按本地时间解析）。`publish.privacy` 必须为 `public` 或未设置。 | YouTube 仅支持定时公开发布；以 UTC RFC 3339（`Z`）格式发送。 |
| 元数据文件（`--meta`） | 有效的 JSON/JSONC，至多 **1 MB**，不含未知属性（视频：`ytup.schema.json`，播放列表：`ytup-playlist.schema.json`）。 | 通过 `InputFileGuard` 打开。可使用 `ytup validate [--playlist]` 在本地验证。 |

错误会以退出代码 `2` 中止命令；警告会在摘要前显示，不会中止上传、更新或播放列表命令。

## API 调用、权限范围与每日配额

YouTube Data API 配额**按 Google Cloud 项目**独立统计：

- **`videos.insert` 独立配额桶**：默认每日 **100 次调用**（自 2026 年 6 月起独立计算）。在 `videos.insert` 中附带 `localizations` 不额外消耗配额。
- **共享每日配额桶**：其余所有方法共享每日 **10,000 个配额单位**。`ytup` 会在摘要和 `--json` 输出中打印计划步骤的精确配额估算。

| API 调用 | 使用的权限范围 | 配额 |
| --- | --- | --- |
| `channels.list` | `youtube.readonly` 或 `youtube.force-ssl` | 1 单位（仅登录时调用一次以缓存频道名称与 Handle） |
| `videos.insert` | `youtube.upload` 或 `youtube.force-ssl` | 独立配额桶：每日 100 次调用中的 1 次 |
| `videos.list` | `youtube.readonly` 或 `youtube.force-ssl` | 1 单位 |
| `videos.update` | `youtube.force-ssl` | 50 单位 |
| `thumbnails.set` | `youtube.upload` 或 `youtube.force-ssl` | 50 单位 |
| `captions.list` | `youtube.force-ssl` | 50 单位 |
| `captions.insert` | `youtube.force-ssl` | 400 单位 |
| `captions.update` | `youtube.force-ssl` | 450 单位 |
| `playlists.list` | `youtube.readonly` 或 `youtube.force-ssl` | 1 单位（每页最多 50 条） |
| `playlists.insert` | `youtube.force-ssl` | 50 单位 |
| `playlists.update` | `youtube.force-ssl` | 50 单位 |
| `playlistItems.list` | `youtube.readonly` 或 `youtube.force-ssl` | 1 单位（每页最多 50 条） |
| `playlistItems.insert` | `youtube.force-ssl` | 50 单位 |
| `playlistItems.update` | `youtube.force-ssl` | 50 单位 |
| `playlistItems.delete` | `youtube.force-ssl` | 50 单位 |

## YouTube API 特殊行为

- **简介长度限制（字符数与 UTF-8 字节数）**：2026 年 11 月及之前的 YouTube Data API 文档规定为 5,000 字节，而 2026 年 12 月 3 日更新的参考文档写为 5,000 字符（与 YouTube 帮助文档一致），但未注明实际行为是否改变。因此，`ytup` 在超过 5,000 个字符时报错误，在超过 5,000 UTF-8 字节时发警告；如果 YouTube 返回 `invalidDescription`，还会提示将长度缩短至 5,000 字节以内。
- **标签静默过滤**：YouTube 先校验 500 字符的合并标签总长，随后静默丢弃超过 100 字符的标签、单字符 ASCII 或 Latin-1 标签以及重复标签。`ytup` 会提前发出警告。
- **自定义缩略图大小限制与频道验证**：自 2026 年 9 月 14 日起，自定义缩略图上限为 50 MB（Movies 类别为 2 MB）且要求已验证频道；如果 YouTube 拒绝缩略图，`ytup` 会附带可操作的提示。
- **字幕替换限制**：`captions.update` 强制执行 **20 MiB** 媒体大小限制（超过 20 MiB 至 100 MiB 的文件会以 HTTP 503 失败），并对自动语音识别（`ASR`）轨道返回 HTTP 403。`ytup update` 会在本地校验 20 MiB 上限并跳过 ASR 轨道。
- **标题测试与对比（Title Test & Compare）锁定**：在 YouTube Studio 中正在进行 Title Test & Compare 实验时，更新 `snippet.title` 会以 `UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE` 失败；`ytup` 会将该错误转为带操作建议的提示。
- **定时发布可见性**：`status.publishAt` 仅在与 `privacyStatus: private` 和将来的 UTC 时间戳配合使用时有效。
- **播放列表更新时清空省略字段**：`playlists.update` 始终要求提供 `snippet.title`，并且只要省略 `snippet.description`、`snippet.defaultLanguage` 或 `localizations`（即使 `part` 中未包含 `localizations`），就会将其**清空**。因此，`ytup playlist update` 始终先读取线上播放列表并重新发送未修改的字段。
- **播放列表关键词标签已弃用**：YouTube 已弃用并忽略 `playlists.snippet.tags`，因此 `ytup playlist` 不接受 `--tags`。
- **播放列表项排序（`--position` / `move`）**：仅当 YouTube Studio 中播放列表的**排序（Ordering）**设为**手动（Manual）**时，在 `playlistItems.insert`/`update` 中设置或更改 `snippet.position` 才会生效。`ytup playlist move` 仅发送 `part=snippet`，以保留现有的 `contentDetails.note` 值。
- **可编辑的播放列表**：仅支持更新标准用户播放列表（`PL` 前缀）和旧版收藏夹（`FL` 前缀）；系统播放列表会返回 `playlistOperationUnsupported`。`ytup` 刻意不包含 `playlists.delete`。
- **“测试中”应用 7 天令牌过期**：只要 Google OAuth 同意屏幕处于**测试中（Testing）**状态，Google 就会在 7 天后使刷新令牌过期（`invalid_grant`）。`ytup` 检测到该错误后会提示重新运行 `ytup auth login`。

## 公开 YouTube Data API v3 不支持的功能

以下功能没有公开的 YouTube Data API v3 端点（已对照 Discovery 修订版 `20261218` 及 `Google.Apis.YouTube.v3` 1.79.0.4355 核实），必须在桌面版 YouTube Studio 中配置：

- 片尾画面与卡片
- 替换已上传视频的媒体文件（`videos.update` 不接受媒体上传）
- 多语言配音音轨
- 按语言区分的缩略图
- 按语言区分的标签
