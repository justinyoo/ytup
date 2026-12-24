# 管理播放列表

从终端列出、查看、创建和更新 YouTube 播放列表，或查看、添加、移除和调整列表中的视频顺序。每次写入都会预览变更前后差异与配额估算，并使用最小权限 OAuth 范围。

> [!NOTE]
> `ytup` 刻意**不**包含播放列表删除功能（`playlists.delete`）。与 `upload` 和 `update` 一样，破坏性删除操作保留在 YouTube Studio 中进行。（`ytup playlist remove` 仅将视频条目从播放列表中移出，绝不会删除该视频或播放列表。）

## 列出与查看播放列表

列出当前已登录频道拥有的播放列表（`youtube.readonly`，每页 50 条消耗 1 个配额单位）：

```bash
ytup playlist list
ytup playlist list --privacy public --limit 10
ytup playlist list --json
```

通过播放列表 ID、`youtube.com/playlist?list=...` 或 YouTube Studio URL 查看播放列表的元数据、本地化内容和视频项（`--limit` 必须配合 `--items` 使用）：

```bash
ytup playlist show --playlist-id PL1234567890abcd

ytup playlist show \
  --playlist-id https://www.youtube.com/playlist?list=PL1234567890abcd \
  --items \
  --limit 25
```

每行视频项都会显示**从 1 开始的位置编号**（`#`）、标题、视频 ID、隐私状态和播放列表项 ID（`Item ID`，在使用 `playlist remove --item-id` 或 `playlist move --item-id` 区分重复条目时非常有用）。

## 创建播放列表

以交互方式创建播放列表，通过引导式提示输入标题、可选简介、隐私状态和可选的本地化内容：

```bash
ytup playlist create
```

或者直接传入选项，先通过 `--dry-run` 在本地预览（不发起任何网络请求，也不向 `~/.ytup` 写入任何内容）：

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

省略 `--dry-run` 可通过交互提示确认，或将其替换为 `--yes` 跳过确认（配合 `--no-input` 或 `--json` 时必须指定）。创建播放列表会调用 `playlists.insert`（50 个配额单位，`youtube.force-ssl`）。省略 `--privacy` 时默认为 `private`。

还可以将播放列表元数据保存在经架构校验的 JSON 文件中（参见 [`samples/playlist.json`](../../../samples/playlist.json) 和[JSON 元数据与架构](../reference/metadata-schema.md#播放列表元数据-json--meta)），并通过 `--meta` 传给 `playlist create` 或 `playlist update`。CLI 选项会覆盖 JSON 中的值：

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

## 更新播放列表元数据

`ytup playlist update` 会先读取播放列表当前状态（`playlists.list`，1 个配额单位，`youtube.readonly`），显示变更前后差异，再在单次 `playlists.update` 调用中应用修改（50 个配额单位，`youtube.force-ssl`）：

```bash
# 预览变更而不执行写入
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --title ".NET Deep Dives (2026)" \
  --privacy public \
  --dry-run

# 交互式字段选择编辑器
ytup playlist update --playlist-id PL1234567890abcd
```

清空可选字段（`--clear-description`，或在不再剩余任何本地化条目时使用 `--clear-language`），或合并与移除本地化内容：

```bash
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --clear-description

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --localized-title "ja=.NET ディープダイブ" \
  --remove-localization ko
```

- **自动保留未修改字段**：只要请求中省略了 `description`、`defaultLanguage` 或 `localizations`（即使 `part` 中未包含 `localizations`），YouTube 的 `playlists.update` 就会将其清空。`ytup` 始终先读取线上播放列表并重新发送未修改的字段，因此编辑标题或隐私状态绝不会清空现有的简介或译文。
- **无变更检测**：如果请求的字段值已与 YouTube 当前值一致，`ytup` 会以退出代码 `0` 退出，不消耗写入配额。
- **频道不匹配警告**：如果目标播放列表所属频道与当前配置文件不同，`ytup` 会在尝试写入前发出警告（并在 `--json` 输出中设置 `channelMismatch: true`）。

## 管理播放列表中的视频

`add` 和 `move` 的自定义 `--position` 值**从 1 开始编号**（`1` 表示第一个视频），且只有在 YouTube Studio 中将播放列表的**排序（Ordering）**设为**手动（Manual）**时才会生效。

添加一个或多个视频（`playlistItems.insert`，每添加一个视频消耗 50 个配额单位）。已在播放列表中的视频默认跳过；传入 `--allow-duplicates` 可再插入一个副本。同时传入 `--position` 与多个视频时，会从该位置开始依次插入：

```bash
ytup playlist add \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ https://youtu.be/abcDEF123_- \
  --position 1 \
  --dry-run
```

按 `--video-id` 移除视频（会移除该视频在播放列表中的所有出现项），或使用 `playlist show --items` 返回的指定 `--item-id` 移除：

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

将视频移动到**从 1 开始编号**的新位置（`playlistItems.update`，50 个配额单位；仅发送 `part=snippet` 以保留现有列表项备注）：

```bash
ytup playlist move \
  --playlist-id PL1234567890abcd \
  --video-id abcDEF123_- \
  --position 1 \
  --dry-run
```

如果同一视频在播放列表中多次出现，`playlist move` 会列出所有匹配的位置与列表项 ID，并提示传入 `--item-id <id>`。

## 关键约束

- **位置从 1 开始编号**：`playlist show --items`、`playlist add --position` 和 `playlist move --position` 均使用从 1 开始的位置编号（`1` 表示第一个视频）。`ytup` 会在内部转换为 YouTube 从 0 开始的 `snippet.position`。
- **指定位置需要手动排序**：只有在 YouTube Studio 中将播放列表的**排序（Ordering）**设为**手动（Manual）**时，YouTube 才会使 `add` 和 `move` 的 `--position` 生效。
- **播放列表标题限制**：1 至 **150 个字符**（视频为 100 个字符），不能包含 `<`、`>` 或 Unicode 行分隔符（`U+2028`）。
- **播放列表关键词标签**：YouTube Data API v3 已弃用且不再支持，因此 `ytup` 不为 `playlist` 提供 `--tags` 标志。
- **仅支持标准用户播放列表**：YouTube 仅允许对标准用户播放列表（`PL` 前缀）和旧版收藏夹（`FL` 前缀）调用 `playlists.update`；更新系统播放列表或从中移除视频项会以 `playlistOperationUnsupported` 失败。

所有 `playlist` 子命令和标志详见[命令与选项](../reference/commands.md#playlist-命令)，验证规则与配额消耗详见[YouTube API 限制与配额](../reference/limits-and-quota.md)。
