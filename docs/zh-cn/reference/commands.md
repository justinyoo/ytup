# 命令与选项

`ytup` 所有命令、选项、环境变量与退出代码的完整 CLI 参考。

## 命令

选择任意命令查看其专用选项与行为。共享标志（`--json`、`--dry-run`、`--no-input`、`--profile`、`--client-secret`）统一在[通用选项](#通用选项)中说明。

| 命令 | 摘要 |
| --- | --- |
| [`ytup auth init`](#ytup-auth-init) | 以仅限当前用户访问的权限安装桌面应用 OAuth `client_secret.json`。 |
| [`ytup auth login`](#ytup-auth-login) | 在浏览器中通过 Google 为指定配置文件登录。 |
| [`ytup auth switch`](#ytup-auth-switch) | 切换当前配置文件。 |
| [`ytup auth list`](#ytup-auth-list) | 列出配置文件、当前标记（`*`）、账号、频道及默认值。 |
| [`ytup auth status`](#ytup-auth-status) | 查看配置文件的 OAuth 客户端、权限、登录状态和默认值。 |
| [`ytup auth logout`](#ytup-auth-logout) | 在 Google 撤销授权并删除本地令牌，保留默认值和客户端文件。 |
| [`ytup auth remove`](#ytup-auth-remove) | 撤销授权并永久删除配置文件及其本地目录。 |
| [`ytup defaults [show]`](#ytup-defaults-show) | 显示配置文件已配置的上传默认值。 |
| [`ytup defaults set`](#ytup-defaults-set) | 设置或合并经校验的按配置文件上传默认值。 |
| [`ytup defaults clear`](#ytup-defaults-clear) | 清除配置文件的全部或选定上传默认值。 |
| [`ytup upload`](#upload-命令) | 本地验证、以私享状态可续传上传、附加素材并发布或定时发布。 |
| [`ytup update`](#update-命令) | 读取 YouTube 当前值、预览变更前后差异并编辑已上传视频。 |
| [`ytup playlist list`](#ytup-playlist-list) | 列出当前已登录频道拥有的播放列表。 |
| [`ytup playlist show`](#ytup-playlist-show) | 查看播放列表的元数据、本地化内容以及可选的视频项。 |
| [`ytup playlist create`](#ytup-playlist-create) | 创建新的播放列表，可设置标题、简介、隐私状态、语言与本地化内容。 |
| [`ytup playlist update`](#ytup-playlist-update) | 读取播放列表当前值、预览差异并编辑播放列表元数据或本地化内容。 |
| [`ytup playlist add`](#ytup-playlist-add) | 向播放列表添加一个或多个视频（可指定从 1 开始的位置）。 |
| [`ytup playlist remove`](#ytup-playlist-remove) | 按视频 ID 或播放列表项 ID 从播放列表中移除一个或多个视频。 |
| [`ytup playlist move`](#ytup-playlist-move) | 在手动排序的播放列表中，将视频移动到从 1 开始编号的新位置。 |
| [`ytup validate`](#validate-命令) | 对照对应架构与 YouTube 限制在本地验证视频或播放列表 JSON 元数据文件。 |
| [`ytup schema`](#schema-命令) | 输出或写入视频或播放列表元数据文件所用的 JSON Schema。 |

## 通用选项

| 选项 | 适用范围 | 说明 |
| --- | --- | --- |
| `--help`、`-h`、`-?` | 所有命令 | 输出命令用法并退出。 |
| `--verbose` | 所有命令 | 输出详细诊断日志（令牌与机密仍会脱敏）。 |
| `--version` | 根命令（`ytup`） | 输出已安装的 CLI 版本（`ytup --version`）。 |
| `--json` | 除 `schema` 外的所有命令 | 向 stdout 输出机器可读的 JSON。参见[脚本与自动化](../guides/automation.md#机器可读的---json)。 |
| `--dry-run` | 写入类命令 | 不执行实际写入而预览变更，适用于 `auth init`、`auth logout`、`auth remove`、`defaults set`、`defaults clear`、`upload`、`update` 以及 `playlist create`/`update`/`add`/`remove`/`move`。 |
| `--no-input` | `auth init`、`auth remove`、`upload`、`update`、`playlist *` | 绝不交互提示或打开浏览器；缺少必填值或确认标志时以退出代码 `2` 或 `3` 退出。 |
| `--profile <name>` | 支持配置文件的命令 | `auth`（不含 `list`）、`defaults`、`upload`、`update` 和 `playlist` 的目标配置文件（kebab-case）；在 `auth switch` 和 `auth remove` 中必填。优先级高于 [`YTUP_PROFILE`](#环境变量)。 |
| `--client-secret <path>` | OAuth 与 `validate` | 用于 `auth login`/`status`/`logout`/`remove`、`upload`、`update`、`playlist` 和 `validate` 的桌面应用 `client_secret.json` 路径。优先级高于 [`YTUP_CLIENT_SECRET`](#环境变量)（`auth init` 使用位置参数）。 |

## `auth` 命令

管理桌面应用 OAuth 客户端文件、Google 登录状态和具名配置文件。

### `ytup auth init`

用法：`ytup auth init [file]`

将下载的 OAuth 客户端文件以仅限当前用户可读权限安装为 `~/.ytup/client_secret.json`（带 `--profile` 时为 `~/.ytup/profiles/<name>/client_secret.json`），并删除原下载文件。省略 `[file]` 时，提供下载文件夹中最新的 `client_secret*.json`，或修复已安装客户端文件的权限。

| 选项 | 说明 |
| --- | --- |
| `[file]` | 可选，已下载的桌面应用 OAuth JSON 文件路径。 |
| `--keep` | 安装后保留源下载文件而非删除。 |
| `--force` | 不经询问直接替换不同的已安装客户端 ID（会删除受影响的本地登录状态）。 |

**通用选项**：`--profile`、`--no-input`、`--dry-run`、`--json`（参见[通用选项](#通用选项)）。

### `ytup auth login`

用法：`ytup auth login`

在浏览器中使用 Google 为配置文件登录。默认请求 `youtube.force-ssl`、`openid` 和 `email`。首次登录时会提示输入配置文件名称（默认为 `default`）。

| 选项 | 说明 |
| --- | --- |
| `--switch` | 登录后立即激活该配置文件。 |
| `--upload-only` | 请求最小权限 `youtube.upload` + `youtube.readonly`（支持私享上传、缩略图以及不含字幕检查的只读 `update --dry-run`）。 |
| `--force` | 当配置文件已登录时，不经提示直接重新登录。 |
| `--timeout <seconds>` | 覆盖默认的 5 分钟浏览器登录超时时间（`10` 至 `3,600` 秒）。 |

**通用选项**：`--profile`、`--json`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup auth switch`

用法：`ytup auth switch --profile <name>`

将已有配置文件设为当前配置文件。

**通用选项**：`--profile`（必填）、`--json`（参见[通用选项](#通用选项)）。

### `ytup auth list`

用法：`ytup auth list`

列出已有配置文件，标记当前配置文件（`*`），并显示登录状态、Google 账号、YouTube 频道、OAuth 客户端来源以及已配置的默认值。

- **通用选项**：`--json`（参见[通用选项](#通用选项)）。

### `ytup auth status`

用法：`ytup auth status`

显示当前（或指定）配置文件的客户端密钥文件、权限警告、登录状态、Google 账号、YouTube 频道、已授予的权限和上传默认值摘要。绝不显示令牌值。

- **通用选项**：`--profile`、`--json`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup auth logout`

用法：`ytup auth logout`

在 Google 撤销访问权限并删除单个配置文件的本地令牌，或配合 `--all` 退出所有已登录的配置文件。保留上传默认值和 OAuth 客户端文件。

| 选项 | 说明 |
| --- | --- |
| `--all` | 一次性退出所有已登录的配置文件（不能与 `--profile` 同时使用）。 |
| `--no-revoke` | 仅删除本地令牌，不在 Google 撤销授权。 |

**通用选项**：`--profile`、`--dry-run`、`--json`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup auth remove`

用法：`ytup auth remove --profile <name>`

永久移除任意配置文件（包括 `default`）：撤销并删除其令牌，并删除其本地目录（上传默认值、已保存进度以及配置文件独立的 OAuth 客户端）。如果被移除的是当前配置文件，则自动切换到首个剩余配置文件或清空当前选择。

| 选项 | 说明 |
| --- | --- |
| `--profile <name>` | 必填。要移除的配置文件名称。 |
| `--force` | 跳过确认提示。 |
| `--no-revoke` | 仅删除本地文件，不在 Google 撤销授权。 |

**通用选项**：`--no-input`、`--dry-run`、`--json`、`--client-secret`（参见[通用选项](#通用选项)）。

## `defaults` 命令

管理可复用的按配置文件上传默认值（仅在 `ytup upload` 期间生效，绝不应用于 `ytup update`）。

### `ytup defaults show`

用法：`ytup defaults [show]`

显示当前或指定配置文件已配置的上传默认值（`show` 可省略）。

- **通用选项**：`--profile`、`--json`（参见[通用选项](#通用选项)）。

### `ytup defaults set`

用法：`ytup defaults set [default options]`

设置或合并配置文件的上传默认值（保存前完成校验）。省略的字段保留现有值；设置 `--description` 会替换已保存的 `--description-file`，反之亦然。

- **支持的字段选项**：`--description`（`-d`）、`--description-file`、`--tags`、`--category`、`--language`、`--playlist`、`--privacy`、`--made-for-kids`、`--synthetic-media`、`--embeddable`、`--public-stats-viewable` 以及 `--license`（取值规则同 [`upload` 命令](#upload-命令)）。
- **通用选项**：`--profile`、`--dry-run`、`--json`（参见[通用选项](#通用选项)）。

### `ytup defaults clear`

用法：`ytup defaults clear [--all | <field flags>]`

清除配置文件的全部或选定上传默认值。

| 选项 | 说明 |
| --- | --- |
| `--all` | 清除该配置文件保存的所有上传默认值。 |
| `<field flags>` | 一个或多个要清除的字段标志：`--description`、`--description-file`、`--tags`、`--category`、`--language`、`--playlist`、`--privacy`、`--made-for-kids`、`--synthetic-media`、`--embeddable`、`--public-stats-viewable`、`--license`。 |

**通用选项**：`--profile`、`--dry-run`、`--json`（参见[通用选项](#通用选项)）。

## `upload` 命令

用法：`ytup upload [options]`

验证输入、显示摘要（含配置文件、账号、频道、步骤和配额）、以私享状态按步骤可续传上传、附加缩略图/字幕/播放列表，最后发布或定时发布。

`--video`（`-v`）设计为具名选项而非位置参数，确保每项输入含义明确，避免传给 `--tags` 或 `--caption` 的值被误判为视频路径。对应的 `--meta` JSON 字段参见[JSON 元数据与架构](metadata-schema.md#架构字段)。

| 选项 | 说明 |
| --- | --- |
| `--video`、`-v` `<file>` | 命令行中可选；可由 JSON 或交互提示提供。 |
| `--meta`、`-m` `<file>` | JSON 元数据文件。内部相对路径相对于其所在目录解析。 |
| `--title`、`-t` | 1 至 100 个字符，不能包含 `<` 或 `>`。 |
| `--description`、`-d` | 至多 5,000 个字符，不能包含 `<` 或 `>`。 |
| `--description-file` `<file>` | 存放简介的文本文件（`.txt`、`.md`，至多 64 KB）。 |
| `--tags` `<tags>` | 以逗号或空格分隔，可重复指定。替换元数据文件中的标签。 |
| `--category` | 类别 ID（如 `"28"`）或常用类别名（如 `"Science & Technology"`）。 |
| `--language` | BCP-47 语言代码（如 `ko` 或 `en-US`）。同时设置 `snippet.defaultLanguage` 和 `snippet.defaultAudioLanguage`。设置了 `localizations` 时必填。 |
| `--localized-title` `<lang>=<title>` | 支持空格分隔的多个值或重复标志。1 至 100 个字符，不能包含 `<` 或 `>`。按语言与 `--meta` 合并。 |
| `--localized-description` `<lang>=<text>` | 支持空格分隔的多个值或重复标志。1 至 5,000 个字符，不能包含 `<` 或 `>`。按语言与 `--meta` 合并；不要对同一语言与 `--localized-description-file` 混用。 |
| `--localized-description-file` `<lang>=<file>` | 支持空格分隔的多个值或重复标志。存放本地化简介的文本文件（`.txt`、`.md`）。按语言与 `--meta` 合并；不要对同一语言与 `--localized-description` 混用。 |
| `--thumbnail` `<file>` | `.jpg`、`.jpeg` 或 `.png`，至多 50 MB（Movies 类别视频为 2 MB）。需要已验证频道。 |
| `--caption` `<lang>=<file>` | 支持空格分隔的多个值（`en=en.srt ko=ko.vtt`）或重复标志。替换元数据文件中同语言的字幕轨道。 |
| `--playlist` | 播放列表 ID 或包含 `list=` 的播放列表 URL。 |
| `--privacy` | `private`（默认）、`unlisted` 或 `public`。上传阶段始终保持私享，直到最后一步才变更。 |
| `--publish-at` `<datetime>` | ISO 8601 日期时间，例如 `2028-01-15T09:00:00+09:00`（无偏移时按本地时间解析）。定时公开发布。 |
| `--made-for-kids` `<bool>` | `true` 或 `false`。未设置时不发送。 |
| `--synthetic-media` `<bool>` | AI 合成内容声明（`true` 或 `false`）。未设置时不发送。 |
| `--embeddable` `<bool>` | `true` 或 `false`。未设置时不发送。 |
| `--public-stats-viewable` `<bool>` | `true` 或 `false`。未设置时不发送。 |
| `--license` | `youtube` 或 `creativeCommon`。未设置时不发送。 |
| `--yes`、`-y` | 跳过确认提示。 |
| `--restart` | 丢弃当前配置文件下该视频文件的已保存进度，开始一次全新上传。 |

**通用选项**：`--no-input`、`--dry-run`（不登录、不上传，仅验证并输出计划）、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

## `update` 命令

用法：`ytup update [options]`

从 YouTube 读取视频当前值，输出变更前后差异与配额估算，并编辑已上传视频的元数据、本地化内容、缩略图、字幕、播放列表或可见性。对应的 `--meta` JSON 字段参见[JSON 元数据与架构](metadata-schema.md#架构字段)。

| 选项 | 说明 |
| --- | --- |
| `--video-id` `<id-or-url>` | 11 位裸 YouTube 视频 ID 或 URL（`youtu.be`、`watch?v=`、`shorts/`、`live/`、`embed/` 或 YouTube Studio URL）。 |
| `--video`、`-v` `<file>` | 先前使用 `ytup` 在当前配置文件中上传过的本地视频文件；从已保存进度中解析视频 ID。 |
| `--meta`、`-m` `<file>` | JSON 元数据文件。相对路径相对于其所在目录解析。命令行选项会覆盖其值。 |
| `--title`、`-t` | 新标题：1 至 100 个字符，不能包含 `<` 或 `>`。 |
| `--description`、`-d` | 新简介：至多 5,000 个字符，不能包含 `<` 或 `>`。 |
| `--description-file` `<file>` | 从 `.txt` 或 `.md` 文件读取新简介。 |
| `--clear-description` | 清空现有简介。 |
| `--tags` `<tags>` | 替换标签（逗号或空格分隔；可重复指定）。 |
| `--clear-tags` | 清空所有现有标签。 |
| `--category` | 类别 ID 或常用类别名。 |
| `--language` | 默认 BCP-47 语言代码（`snippet.defaultLanguage` 与 `snippet.defaultAudioLanguage`）。 |
| `--localized-title` `<lang>=<title>` | 按语言合并本地化标题；可重复指定。 |
| `--localized-description` `<lang>=<text>` | 按语言合并本地化简介；可重复指定。 |
| `--localized-description-file` `<lang>=<file>` | 从 `.txt` 或 `.md` 文件读取本地化简介；可重复指定。 |
| `--remove-localization` `<lang>` | 按 BCP-47 语言代码移除本地化条目；可重复指定。 |
| `--thumbnail` `<file>` | 上传新的自定义缩略图（`.jpg`、`.jpeg` 或 `.png`；至多 50 MB，Movies 类别为 2 MB）。需要已验证频道。 |
| `--force-thumbnail` | 即使 `--meta` 中的缩略图与已保存指纹一致也强制重新上传。 |
| `--caption` `<lang>=<file>` | 新增字幕轨道或替换同语言匹配的 non-ASR 轨道（替换时上限 20 MiB）；可重复指定。 |
| `--playlist` `<playlist>` | 将视频添加到一个或多个播放列表（ID 或 URL；可重复指定；已在列表中则跳过）。 |
| `--remove-playlist` `<playlist>` | 从一个或多个播放列表中移除视频（ID 或 URL；可重复指定）。 |
| `--privacy` | `private`、`unlisted` 或 `public`。除非同时设置 `--publish-at`，否则会取消现有定时发布计划。 |
| `--publish-at` `<datetime>` | 定时未来的公开发布（ISO 8601；无偏移时按本地时间解析）。 |
| `--made-for-kids` `<bool>` | 声明视频是否面向儿童（`true` 或 `false`）。 |
| `--synthetic-media` `<bool>` | 披露逼真的修改或合成（AI 生成）内容（`true` 或 `false`）。 |
| `--embeddable` `<bool>` | 是否允许其他网站嵌入该视频（`true` 或 `false`）。 |
| `--public-stats-viewable` `<bool>` | 是否公开展示扩展统计信息（`true` 或 `false`）。 |
| `--license` | `youtube` 或 `creativeCommon`。 |
| `--yes`、`-y` | 跳过确认提示（配合 `--no-input` 或 `--json` 应用实时写入时必填）。 |

**通用选项**：`--no-input`、`--dry-run`（使用只读权限登录以输出差异，不执行写入）、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

## `playlist` 命令

列出、查看、创建和更新 YouTube 播放列表，并管理其中的视频项。刻意不包含播放列表删除功能（`playlists.delete`）。

### `ytup playlist list`

用法：`ytup playlist list [options]`

列出当前已登录频道拥有的播放列表（`playlists.list`、`youtube.readonly`，每页 50 条消耗 1 个配额单位）。

| 选项 | 说明 |
| --- | --- |
| `--privacy` | 按隐私状态筛选播放列表：`private`、`unlisted` 或 `public`。 |
| `--limit` `<count>` | 返回的播放列表数量上限（`1` 或更大）。 |

**通用选项**：`--no-input`、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup playlist show`

用法：`ytup playlist show [options]`

显示播放列表的元数据、本地化内容以及可选的视频项（`playlists.list`，1 个配额单位；`youtube.readonly`）。

| 选项 | 说明 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 播放列表 ID、`youtube.com/playlist?list=<id>` 或 `studio.youtube.com/playlist/<id>/videos`。省略时进入交互式提示。 |
| `--items` | 同时列出播放列表中的视频项（`playlistItems.list`，每页 50 条消耗 1 个配额单位），显示从 1 开始的位置编号和列表项 ID。 |
| `--limit` `<count>` | 获取的列表项数量上限（`1` 或更大；必须配合 `--items` 使用）。 |

**通用选项**：`--no-input`、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup playlist create`

用法：`ytup playlist create [options]`

创建新的播放列表（`playlists.insert`，50 个配额单位，`youtube.force-ssl`）。

| 选项 | 说明 |
| --- | --- |
| `--meta`、`-m` `<file>` | JSON 播放列表元数据文件（`ytup-playlist.schema.json`）。内部相对路径相对于其所在目录解析。命令行选项会覆盖其值。 |
| `--title`、`-t` | 必填（或由 `--meta` / 交互提示提供）。1 至 150 个字符，不能包含 `<`、`>` 或 `U+2028`。 |
| `--description`、`-d` | 至多 5,000 个字符，不能包含 `<` 或 `>`。 |
| `--description-file` `<file>` | 从 `.txt` 或 `.md` 文件读取简介（至多 64 KB）。 |
| `--privacy` | `private`（默认）、`unlisted` 或 `public`。 |
| `--language` | 默认 BCP-47 语言代码（`snippet.defaultLanguage`）。设置了本地化内容时必填。 |
| `--localized-title` `<lang>=<title>` | 本地化标题（1 至 150 个字符）。支持空格分隔的多个值或重复标志；按语言与 `--meta` 合并。 |
| `--localized-description` `<lang>=<text>` | 可选的本地化简介（至多 5,000 个字符）。支持空格分隔的多个值或重复标志；按语言与 `--meta` 合并。 |
| `--localized-description-file` `<lang>=<file>` | 从 `.txt` 或 `.md` 文件读取本地化简介。支持空格分隔的多个值或重复标志；按语言与 `--meta` 合并。 |
| `--yes`、`-y` | 跳过确认提示（配合 `--no-input` 或 `--json` 执行实时写入时必填）。 |

**通用选项**：`--no-input`、`--dry-run`（不登录、不写入，仅在本地验证并输出计划）、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup playlist update`

用法：`ytup playlist update [options]`

从 YouTube 读取播放列表当前值（`playlists.list`，1 个配额单位，`youtube.readonly`），预览变更前后差异，保留未修改的 `description`、`defaultLanguage` 和 `localizations`，并更新播放列表（`playlists.update`，50 个配额单位，`youtube.force-ssl`）。

| 选项 | 说明 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 播放列表 ID 或 URL。省略时进入交互式提示。 |
| `--meta`、`-m` `<file>` | JSON 播放列表元数据文件（`ytup-playlist.schema.json`）。相对路径相对于其所在目录解析。命令行选项会覆盖其值；设置 `"description": ""` 或 `"language": ""` 可清空对应字段。 |
| `--title`、`-t` | 新标题：1 至 150 个字符，不能包含 `<`、`>` 或 `U+2028`。 |
| `--description`、`-d` | 新简介：至多 5,000 个字符，不能包含 `<` 或 `>`。 |
| `--description-file` `<file>` | 从 `.txt` 或 `.md` 文件读取新简介。 |
| `--clear-description` | 清空现有简介。 |
| `--privacy` | `private`、`unlisted` 或 `public`。 |
| `--language` | 默认 BCP-47 语言代码（`snippet.defaultLanguage`）。 |
| `--clear-language` | 清空默认语言（仅当不再剩余任何本地化条目时允许）。 |
| `--localized-title` `<lang>=<title>` | 按语言合并本地化标题。支持空格分隔的多个值或重复标志。 |
| `--localized-description` `<lang>=<text>` | 按语言合并本地化简介。支持空格分隔的多个值或重复标志。 |
| `--localized-description-file` `<lang>=<file>` | 从 `.txt` 或 `.md` 文件读取本地化简介。支持空格分隔的多个值或重复标志。 |
| `--remove-localization` `<lang>` | 按 BCP-47 语言代码移除本地化条目。支持空格分隔的多个值或重复标志。 |
| `--yes`、`-y` | 跳过确认提示（配合 `--no-input` 或 `--json` 执行实时写入时必填）。 |

**通用选项**：`--no-input`、`--dry-run`（使用 `youtube.readonly` 读取并输出差异，不执行写入）、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup playlist add`

用法：`ytup playlist add [options]`

检查播放列表（`playlists.list` 和 `playlistItems.list`，`youtube.readonly`）并向其中添加一个或多个视频（`playlistItems.insert`，每添加一个视频消耗 50 个配额单位，`youtube.force-ssl`）。

| 选项 | 说明 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 目标播放列表 ID 或 URL。省略时进入交互式提示。 |
| `--video-id` `<id-or-url>` | 一个或多个 YouTube 视频 ID 或 URL。支持空格分隔的多个值或重复标志；除非设置 `--allow-duplicates`，否则跳过已在播放列表中的视频。 |
| `--position` `<number>` | 可选，从 1 开始的目标位置（`1` 表示第一个视频）。需要在 YouTube Studio 中设为手动排序（Manual）。传入多个视频时从 `<number>` 开始依次插入。 |
| `--allow-duplicates` | 即使视频已在播放列表中也仍执行插入。 |
| `--yes`、`-y` | 跳过确认提示（配合 `--no-input` 或 `--json` 执行实时写入时必填）。 |

**通用选项**：`--no-input`、`--dry-run`（使用 `youtube.readonly` 读取并预览待添加项，不执行写入）、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup playlist remove`

用法：`ytup playlist remove [options]`

检查播放列表（`playlists.list` 和 `playlistItems.list`，`youtube.readonly`）并从中移出一个或多个视频（`playlistItems.delete`，每项消耗 50 个配额单位，`youtube.force-ssl`）。不会删除视频或播放列表本身。

| 选项 | 说明 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 目标播放列表 ID 或 URL。省略时进入交互式提示。 |
| `--video-id` `<id-or-url>` | 要从播放列表中移除的一个或多个视频 ID 或 URL。支持空格分隔的多个值或重复标志。 |
| `--item-id` `<item-id>` | 要移除的特定播放列表项 ID（来自 `playlist show --items`）。支持空格分隔的多个值或重复标志。 |
| `--yes`、`-y` | 跳过确认提示（配合 `--no-input` 或 `--json` 执行实时写入时必填）。 |

**通用选项**：`--no-input`、`--dry-run`（使用 `youtube.readonly` 读取并预览待移除项，不执行写入）、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

### `ytup playlist move`

用法：`ytup playlist move [options]`

读取播放列表项（`playlists.list` 和 `playlistItems.list`，`youtube.readonly`），并在手动排序的播放列表中将一个视频移动到从 1 开始编号的新位置（`playlistItems.update`，`part=snippet`，50 个配额单位，`youtube.force-ssl`）。

| 选项 | 说明 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 目标播放列表 ID 或 URL。省略时进入交互式提示。 |
| `--video-id` `<id-or-url>` | 要移动的视频 ID 或 URL。不能与 `--item-id` 同时使用。 |
| `--item-id` `<item-id>` | 要移动的特定播放列表项 ID（来自 `playlist show --items`）。当同一视频在播放列表中多次出现时必填。 |
| `--position` `<number>` | 从 1 开始的目标位置（`1` 表示第一个视频）。需要在 YouTube Studio 中设为手动排序（Manual）。 |
| `--yes`、`-y` | 跳过确认提示（配合 `--no-input` 或 `--json` 执行实时写入时必填）。 |

**通用选项**：`--no-input`、`--dry-run`（使用 `youtube.readonly` 读取并预览位置变更，不执行写入）、`--json`、`--profile`、`--client-secret`（参见[通用选项](#通用选项)）。

## `validate` 命令

用法：`ytup validate [--playlist] <meta.json>`

在本地对照对应架构与 YouTube 限制检查视频或播放列表元数据文件，无需登录，也不会访问 YouTube。

| 参数 / 选项 | 说明 |
| --- | --- |
| `<meta.json>` | 必填，待验证的 JSON 元数据文件路径。 |
| `--playlist` | 按播放列表架构（`ytup-playlist.schema.json`）和播放列表限制验证，而非按视频元数据验证。 |

**通用选项**：`--json`、`--client-secret`（参见[通用选项](#通用选项)）。

## `schema` 命令

用法：`ytup schema [--playlist] [--output <file>]`

将视频或播放列表元数据文件的 JSON Schema 输出到 stdout，或写入指定文件。

| 选项 | 说明 |
| --- | --- |
| `--playlist` | 输出播放列表元数据架构（`ytup-playlist.schema.json`），而非视频元数据架构。 |
| `--output`、`-o` `<file>` | 将生成的架构写入 `<file>`，而非输出到 stdout。 |

**通用选项**：`--help`、`--verbose`（不接受 `--json` 或 `--dry-run`；参见[通用选项](#通用选项)）。

## 环境变量

| 变量 | CLI 覆盖项 | 用途 |
| --- | --- | --- |
| `YTUP_HOME` | — | 覆盖默认 `~/.ytup`（Windows 为 `%USERPROFILE%/.ytup`）配置文件夹的绝对路径。 |
| `YTUP_PROFILE` | [`--profile`](#通用选项) | 覆盖 `config.json` 中保存的当前配置文件。 |
| `YTUP_CLIENT_SECRET` | [`--client-secret`](#通用选项) | 覆盖按配置文件独立安装和共享安装的 `client_secret.json` 文件。 |

## 退出代码

| 退出代码 | 含义 |
| --- | --- |
| `0` | 成功，包括 `--dry-run`、“already uploaded”和“nothing to change”。 |
| `1` | 上传、更新或 API 调用失败，或拒绝了确认提示。 |
| `2` | 元数据或选项无效、缺少必填值，或在无提示模式下缺少 `--yes` 或 `--force`。 |
| `3` | 需要登录或登录失败。 |
| `130` | 通过 Ctrl+C / SIGTERM 取消。 |

## 选项排序

`--help` 按任务顺序而非字母顺序列出命令和选项（遵循 [clig.dev](https://clig.dev/#help) 和 `dotnet` 惯例；System.CommandLine 会保留声明顺序）：

1. 位置参数（显示在独立分区中）。
2. 主要选项，按元数据文件字段顺序排列（目标/元数据、详情、本地化、附件、可见性）。
3. 大多数运行保持未设置的细节选项（如 `--made-for-kids` 等状态声明）。
4. 运行控制项（`--no-input`、`--yes`、`--dry-run`、`--restart`、`--force`、`--json`）。
5. 配置覆盖项（`--profile`、`--client-secret`）。
6. 自动添加的通用选项（`--help`、`-h`、`-?`、根命令的 `--version`、`--verbose`）。

顶层命令按使用顺序排列：`auth`、`defaults`、`upload`、`update`、`playlist`，随后是辅助命令 `validate` 和 `schema`。
