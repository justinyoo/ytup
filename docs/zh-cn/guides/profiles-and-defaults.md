# 配置文件与上传默认值

通过具名配置文件管理多个 Google 账号与 YouTube 频道（包括品牌账号频道），并为每个配置文件保存可复用的频道级上传默认值。

## 配置文件与多账号

**配置文件**（profile）是一个具名登录配置，对应一个 Google 账号和一个 YouTube 频道。早期的单账号登录会自动识别为 `default` 配置文件，无需迁移。

### 命名规则

配置文件名称采用 **kebab-case** 格式，**匹配时不区分大小写**，**显示时保留原始大小写**：

- 允许的字符：ASCII 字母（`a`–`z`、`A`–`Z`）、数字（`0`–`9`）和单个连字符（`-`），最长 64 个字符。
- 允许以数字开头（例如 `2nd-channel`、`work`、`matdaAIga`、`team-2026`）。
- 匹配时忽略大小写（`--profile matdaaiga` 可匹配 `matdaAIga`），同时在显示时保留原始输入的大小写（`default` 始终为小写）。
- `default` 只是首个配置文件的建议名称（也是早期单账号登录的自动识别名称），可以像其他配置文件一样移除。
- 拒绝以下命名：以连字符开头或结尾（`-work`、`work-`）、连续连字符（`work--2`）、空格、路径分隔符、超过 64 个字符的名称，以及操作系统保留的设备名称（`con`、`nul`、`com1` 等）。

### 选择与切换配置文件

配置文件按以下优先级顺序解析：

1. 命令行参数 `--profile <name>`
2. 环境变量 `YTUP_PROFILE`
3. 通过 `ytup auth switch --profile <name>` 保存的当前配置文件（首次执行 `ytup auth login` 时自动设置；存在旧版登录时为 `default`）

交互式 `ytup auth login` 行为说明：

- **首次登录（尚无配置文件）**：提示输入配置文件名称（默认为 `default`），并将其设为当前配置文件。
- **当前配置文件已过期或已退出登录**：直接为当前配置文件重新登录。
- **当前配置文件已处于登录状态**（未传 `--profile` 或 `--force`）：提供取消、新增配置文件（依次建议 `default`、`default-1`……）或重新登录选项。传入 `--profile` 时，重新登录前会询问 `[y/N] (N)`。
- **登录非当前配置文件**：传入 `--switch` 可立即将其激活；否则在交互式终端中会询问 `Switch active profile to '<name>'? [y/N] (N)`。

登录、切换和查看配置文件：

```bash
# 首次登录：提示输入配置文件名称（默认为 'default'）
# 并将其设为当前配置文件
ytup auth login

# 登录第二个账号或品牌账号频道
# （加上 --switch 立即激活）
ytup auth login --profile work --switch

# 后续切换当前配置文件（必须已存在）
ytup auth switch --profile work

# 查看所有配置文件、当前配置文件或指定配置文件
ytup auth list
ytup auth status
ytup auth status --profile work
```

在不切换当前配置文件的情况下，单次向另一个配置文件上传或更新视频：

```bash
ytup upload \
  --profile work \
  --video demo.mp4 \
  --title "Work demo"
```

退出登录或永久移除配置文件：

```bash
# 退出单个配置文件或所有已登录的配置文件
# （保留上传默认值和 OAuth 客户端文件）
ytup auth logout --profile work
ytup auth logout --all

# 永久移除配置文件（包括令牌、默认值、已保存的进度
# 以及该配置文件独立的 OAuth 客户端）
ytup auth remove --profile work
```

上传进度按配置文件相互隔离，因此可以将同一视频文件分别上传到多个频道，第二个频道不会误报“Nothing to do”。如需为某个配置文件单独分配 Google Cloud 项目与配额，参见[可选的按配置文件独立 OAuth 客户端](../getting-started/google-cloud-setup.md#可选的按配置文件独立-oauth-客户端)。

## 配置文件上传默认值

每个配置文件都可保存可复用的频道级默认值，切换配置文件时自动带入对应频道的标准设置。

为 `work` 配置文件设置上传默认值：

```bash
ytup defaults set --profile work \
  --category "Science & Technology" \
  --language ko \
  --tags dotnet ai \
  --playlist "PL..." \
  --privacy unlisted \
  --made-for-kids false \
  --description-file ./channel-footer.md
```

预览、查看或清除默认值：

```bash
# 保存前预览变更
ytup defaults set --profile work --privacy public --dry-run

# 查看当前或指定配置文件的默认值
# （'show' 可省略）
ytup defaults
ytup defaults show --profile work

# 清除单个字段或全部默认值
ytup defaults clear --profile work --description --tags
ytup defaults clear --profile work --all
```

### 支持的默认值字段

`--description`（`-d`）、`--description-file`（保存为绝对路径）、`--tags`、`--category`、`--language`、`--playlist`、`--privacy`（`private`、`unlisted`、`public`）、`--made-for-kids`、`--synthetic-media`、`--embeddable`、`--public-stats-viewable` 以及 `--license`。

单视频专用字段（`--video`、`--title`、`--localized-title`、`--localized-description`、`--localized-description-file`、`--thumbnail`、`--caption`、`--publish-at`）不会纳入默认值。

### 默认值行为说明

- `defaults set` 会与现有默认值增量合并，并在保存前校验每个字段。设置 `--description` 会替换已保存的 `--description-file`，反之亦然。
- 执行 `ytup upload` 时，命令行选项、`--meta` JSON 值和交互式提示均会逐字段覆盖配置文件默认值（包括 `description` 和 `tags`）。详见[值合并优先级](../reference/metadata-schema.md#值合并优先级)。
- 在交互引导模式（`ytup upload`）下：
  - 跳过简介编辑器会保留默认简介；打开编辑器则会以默认简介或默认简介文件的内容预填作为可编辑模板。
  - 标签留空会保留默认标签。
  - 默认隐私状态会排在可见性选择器的首位。
- 配置文件上传默认值**仅适用于 `ytup upload`**——绝不会应用于 `ytup update`。
- 执行 `ytup auth logout` 和 `ytup auth logout --all` 会保留默认值；只有执行 `ytup defaults clear` 或 `ytup auth remove` 才会将其删除。
