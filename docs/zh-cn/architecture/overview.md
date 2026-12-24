# 架构概览

介绍 `ytup` 的设计目标、存储库布局、上传与更新流水线、取消机制、续传状态、机器可读自动化内部实现以及测试覆盖范围。

## 目标与范围

`ytup` 是一个基于 .NET 11 的命令行工具（同时以 .NET 全局工具和 Node.js 原生二进制 npm 包分发，并配套 AI 代理技能），用于从终端上传、更新和发布 YouTube 视频。

核心设计目标：

- 单条命令完成上传、附加缩略图/字幕/播放列表，以及发布或定时发布。
- 在所有前置步骤全部成功之前，始终保持视频为**私享**（`private`）状态。
- 重新运行时从失败或中断的步骤继续执行，并按账号/频道配置文件隔离进度。
- 通过读取-合并-写入差异流程（`ytup update`）安全编辑已上传视频，避免误覆盖无关字段。
- 在消耗 API 配额之前先在本地对照 YouTube 限制完成验证。
- 同时支持人工操作（交互式提示、CLI 选项、JSON 元数据）以及机器/代理自动化（`--no-input`、`--yes`、限定范围的 `--dry-run`、`--json`）。
- 规避同类工具中常见的 OAuth、令牌存储和文件处理安全漏洞（参见[安全设计](security.md)）。

不在范围内：MCP 服务器、替换已上传视频的媒体文件、片尾画面、卡片、多语言配音音轨、按语言区分的缩略图以及按语言区分的标签（参见[公开 YouTube Data API v3 不支持的功能](../reference/limits-and-quota.md#公开-youtube-data-api-v3-不支持的功能)）。

## 存储库架构

```mermaid
flowchart TB
    subgraph Agents["AI 代理技能 - skills/"]
        Skills["ytup-setup, ytup-prepare, ytup-upload, ytup-update"]
        Manifests["跨代理插件与插件市场清单"]
    end
    subgraph Npm["npm 分发 - npm/"]
        Launcher["ytup.js Node.js 启动器"]
    end
    subgraph Cli["YouTubeUpload.Cli - dotnet tool"]
        Cmd["System.CommandLine 命令"]
        Ui["Spectre.Console 提示、表格与进度条"]
        JsonOut["源生成的 --json DTO"]
    end
    subgraph Core["YouTubeUpload.Core"]
        Meta["Metadata：模型、JSON 上下文、架构、合并与验证"]
        Prof["Profiles：命名、配置、身份与上传默认值"]
        Up["Upload：规划器、编排器、状态存储、IYouTubeClient"]
        Upd["Update：补丁、验证器、规划器、编排器"]
        Sec["Security：应用路径、受保护文件、InputFileGuard、脱敏器"]
        Auth["Auth：Google OAuth、令牌数据存储、客户端密钥"]
        Api["Api：GoogleYouTubeClient"]
    end
    Skills --> Launcher
    Skills --> Cmd
    Launcher --> Cmd
    Cmd --> Ui
    Cmd --> JsonOut
    Cmd --> Meta
    Cmd --> Prof
    Cmd --> Up
    Cmd --> Upd
    Cmd --> Auth
    Upd --> Up
    Upd --> Meta
    Upd --> Sec
    Up --> Sec
    Prof --> Sec
    Auth --> Prof
    Auth --> Sec
    Api --> Up
```

- **`src/YouTubeUpload.Core`**：元数据模型（`VideoMetadata`、`PlaylistMetadata`）、System.Text.Json 源生成上下文与 JSON Schema 导出器、视频/播放列表引用解析、合并与验证、配置文件命名/配置/默认值存储、上传、更新与播放列表（`Playlists/`）的规划器及编排器、`IYouTubeClient` 与 `GoogleYouTubeClient`、OAuth 以及安全原语。
- **`src/YouTubeUpload.Cli`**：System.CommandLine 命令（`auth`、`defaults`、`upload`、`update`、`playlist`、`validate`、`schema`）、Spectre.Console 交互提示与渲染器、源生成的 `--json` 输出模型（`CliJsonModels.cs` / `CliJsonContext.cs`），以及 `.NET tool` 打包配置。
- **`npm/`**：零依赖的 Node.js 启动器（`@ytup/cli`）以及打包和冒烟测试脚本，直接复用 `YouTubeUpload.Cli` 产出的 6 个独立 RID 二进制文件（参见[分发与发布](distribution-and-release.md)）。
- **`skills/`** 与根目录插件清单：四个独立的代理技能（`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`）、参考文档、Vally 能力评测，以及跨代理插件市场/插件清单。
- **`website/`**：部署到 GitHub Pages 的 Astro + Starlight 静态文档网站。自定义 Content Layer 加载器（`website/src/loaders/ytupDocsLoader.ts`）直接以 `docs/` 作为单一事实来源，自动转换相对链接、提示框、同步安装/Shell 选项卡、Mermaid 图表与表格滚动容器；`sync-assets.mjs` 发布 `/schemas/ytup.schema.json` 和 `/schemas/ytup-playlist.schema.json`，`starlight-llms-txt` 生成 `/llms*.txt`。
- **`tests/YouTubeUpload.Tests`**、**`npm/tests/`**、**`tests/skills/`** 和 **`website/tests/`**：覆盖 .NET 与 Node.js 的离线自动化测试套件。

### 单一工具标识（`AppName`）

工具名称 `ytup` 在 [`Directory.Build.props`](../../../Directory.Build.props) 中统一定义为 `AppName`，并通过程序集元数据（`AppInfo`）暴露给代码。该标识控制：

- NuGet 包 ID、`ToolCommandName` 和 CLI 程序集名称（`ytup.exe` / `ytup.dll`）；
- `--help` 用法行和可操作提示中的命令名（如 `"Run 'ytup auth login'"`）；
- 配置文件夹 `~/.ytup` 及环境变量前缀（`YTUP_HOME`、`YTUP_CLIENT_SECRET`、`YTUP_PROFILE`）；
- 架构文件名（`ytup.schema.json`、`ytup-playlist.schema.json`）、Windows DPAPI 熵值以及 API 客户端应用名称。

截至 2026 年 12 月，`ytup` 在 NuGet、PyPI、crates.io 和 Homebrew 上均可用；而在 npm 上，服务端名称相似度过滤器会拦截无作用域的 `ytup`，因此 npm 包以 `@ytup/cli` 发布，但对外依然暴露 `ytup` 命令。更改 `AppName` 会改变配置文件夹路径和 DPAPI 熵值，导致现有登录状态与已保存进度无法读取。

### 元数据模型、架构与示例夹具

- `VideoMetadata` 和 `PlaylistMetadata` 是通过 System.Text.Json 源生成反序列化的 C# 记录类型。对应的 JSON Schema 通过 `System.Text.Json.Schema.JsonSchemaExporter` 从这些记录类型生成，附加说明与 YouTube 限制注解后提交为 [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) 和 [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json)。如果任一提交文件与对应模型出现漂移，`SchemaTests` 会失败。
- [`samples/video.json`](../../../samples/video.json) 提供完整的本地上传试运行夹具（10 秒测试视频、`description.md`、`description-ko.md`、韩语本地化元数据、1280×720 缩略图、英/韩字幕，且不含会过期的定时发布时间）；[`samples/playlist.json`](../../../samples/playlist.json) 提供本地播放列表试运行夹具，复用英文和韩文简介文件。测试视频通过 ffmpeg 的 `testsrc2` 图样与 440 Hz 正弦音生成：

  ```bash
  ffmpeg \
    -f lavfi -i testsrc2=size=1280x720:rate=30 \
    -f lavfi -i sine=frequency=440:sample_rate=48000 \
    -t 10 \
    -c:v libx264 -pix_fmt yuv420p \
    -c:a aac -b:a 128k \
    -movflags +faststart \
    video.mp4
  ```

## 上传流程

```mermaid
flowchart LR
    A["验证"] --> B["摘要与确认"]
    B --> C["授权范围"]
    C --> D["以私享状态上传<br/>可续传上传"]
    D --> E["缩略图"]
    E --> F["字幕"]
    F --> G["播放列表"]
    G --> H{"发布"}
    H -->|"public/unlisted"| I["videos.update 隐私状态"]
    H -->|"定时发布"| J["videos.update private + publishAt"]
    H -->|"private"| K["无变更"]
```

1. **验证**：在本地验证合并后的元数据（参见[YouTube API 限制与配额](../reference/limits-and-quota.md)）。
2. **规划**：对照已保存的进度计算剩余步骤、所需 OAuth 权限范围和配额消耗；打印摘要并请求确认（`--yes` 跳过确认；非交互运行缺少 `--yes` 时拒绝上传）。
3. **上传**：通过 `videos.insert` 以 8 MB 分块执行可续传上传（每块超时 10 分钟），始终以 `privacyStatus: private` 上传。默认发送 `part=snippet,status`；当 `localizations` 非空时发送 `part=snippet,status,localizations`，不产生额外 API 调用。
4. **缩略图**：调用 `thumbnails.set`。
5. **字幕**：按轨道逐一调用 `captions.insert`。
6. **播放列表**：调用 `playlistItems.insert`。
7. **发布**：目标为 `public` 或 `unlisted` 时，先调用 `videos.list` 获取当前状态，再调用 `videos.update` 更新隐私状态；目标为定时发布时，发送 `private` 和 `publishAt`（并再次校验时间戳仍位于未来）；目标为 `private` 时不发送任何请求。
8. 输出观看 URL 与 YouTube Studio URL（带 `--json` 时输出结构化 JSON）。

任何失败都会在发布步骤前终止执行，确保视频保持私享状态。

### 状态字段保留

`videos.update` 会替换整个 `status` 部分并重置未提交的可变字段。因此，发布步骤会从 `videos.list` 复制所有可变字段（`embeddable`、`license`、`publicStatsViewable`、`selfDeclaredMadeForKids`、`containsSyntheticMedia`），仅覆盖显式指定的项。在 `videos.insert` 中仅发送已指定的字段，使未设置的布尔值保持缺失状态。`madeForKids` 为只读字段，绝不发送。`publishAt` 会格式化为 UTC RFC 3339（`2028-01-15T00:00:00Z`），避免 Google 客户端库序列化出如 `+09` 之类的偏移格式。

### 续传状态与按配置文件隔离

每个步骤完成后进度都会保存到 `~/.ytup` 下——绝不保存在视频文件旁——因为其中可能包含可续传上传会话 URI（相当于持有者凭证）。状态文件采用与 OAuth 令牌相同的保护机制（参见[令牌与状态存储](security.md#令牌与状态存储)）：

- `default` 配置文件保留 `~/.ytup/state/` 以及旧版 `(canonical path, size, last-write time)` 的 SHA-256 键，因此引入配置文件功能之前的状态无需迁移即可续传。
- 其他配置文件将状态存放在 `~/.ytup/profiles/<name>/state/`，并将规范化后的配置文件名混入键值，从而允许将同一视频文件独立上传到多个频道。
- 修改视频文件会改变其键并触发全新上传。
- 中断的上传会从已保存的会话 URI 续传（若会话已过期则自动重新开始上传）。已完成的步骤会跳过；缩略图文件变动时会重新上传；字幕轨道以 `(language, name)` 为键；若目标可见性或定时发布时间发生改变，发布步骤会重新执行。
- `--restart` 会忽略已保存进度，并且仅在正式上传开始前一刻才删除旧状态，因此 `--restart --dry-run` 或拒绝确认都会保留原有进度。
- `UploadState` 记录逐字段哈希（`title`、`description`、`tags`、`localizations`）以及已应用的 `category`、`language`、状态标志和字幕文件指纹（`AppliedMetadataState`）。修改这些字段后再次运行 `ytup upload` 会发出警告并给出可直接运行的 `ytup update` 命令（未记录哈希的旧状态文件不会产生误报）。

## 更新流程

`ytup update` 通过 5 阶段读取-合并-写入流水线编辑已上传的视频：

1. **目标解析**：依次按 `--video-id`（11 位裸 ID 或受支持的 YouTube URL）、`--video <file>`（通过已保存的 `UploadState`）、`--meta` 中的 `video` 字段（指定 `--video-id` 时忽略）或交互式提示解析目标视频。
2. **合并优先级**：**命令行选项 > `--meta` JSON > 当前 YouTube 值**（未传入编辑标志时，为**交互式字段选择 > 当前 YouTube 值**）。刻意不应用配置文件上传默认值（`ytup defaults`），避免单字段编辑覆盖视频原有元数据。
3. **阶段 1 — 读取（最小权限）**：使用 `youtube.readonly`（`youtube.force-ssl` 同样满足）连接并调用 `videos.list(part=snippet,status,localizations)`。如果目标视频所属频道与当前配置文件缓存的频道不同，则发出 `channelMismatch` 警告。在交互模式下未传任何编辑标志时，打印当前值并启动预填当前值的 Spectre `MultiSelectionPrompt`（`PromptAsync`）。`captions.list`（`youtube.force-ssl`）和 `playlistItems.list`（`youtube.readonly`）仅在最终补丁确实需要时按需延迟调用。
4. **合并与差异计算**：
   - **`snippet`**：完整保留 `title`、`categoryId`、`description`、`tags`、`defaultLanguage` 和 `defaultAudioLanguage`，防止 YouTube 将 `defaultAudioLanguage` 重置为 `en-US`。`--clear-description`/`--clear-tags`（或 `--meta` 中的 `""`/`[]`）可清空可选字段。
   - **`status`**：保留可变字段并始终发送当前的 `privacyStatus`，防止强制私享或仅限会员的视频触发 `403 forbiddenPrivacySetting`。传入 `--privacy` 而不传 `--publish-at` 会取消现有定时发布计划。
   - **`localizations`**：按语言不区分大小写合并。移除最后一个非默认语言本地化时，发送仅包含默认语言条目的映射，因为 YouTube 会忽略空映射 `{}`。
   - **最小化 parts**：仅将发生变化的 part 合并为单次 `videos.update` 调用（50 单位）；无差异时正常退出（`isNoOp: true`）。
   - **缩略图、字幕与播放列表**：自动跳过 `--meta` 中与已保存状态指纹一致的缩略图和字幕（命令行标志或 `--force-thumbnail` 可覆盖）；通过 `captions.update` 替换匹配的 non-ASR 字幕轨道（本地强制校验 20 MiB 上限）或通过 `captions.insert` 新增轨道；通过 `playlistItems.list` 对播放列表添加去重，并在 `--remove-playlist` 时移除匹配项。
5. **摘要、`--dry-run`、确认与阶段 2 — 写入**：渲染变更前后差异、读写配额估算和权限状态。`--dry-run` 在写入前停止。执行写入前，仅当写操作超出读客户端已有权限时才升级权限范围（仅缩略图为 `youtube.upload`；元数据、字幕或播放列表为 `youtube.force-ssl`），写入完成后同步匹配到的本地 `UploadState`。

## 配置文件、交互提示与取消机制

### 配置文件存储模型

- 配置文件名采用不区分大小写、保留显示大小写的 kebab-case（`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`，最长 64 字符，拒绝操作系统保留设备名）。存储路径、令牌键和上传状态键统一使用小写规范键，同时 `profile.json` 保留用户输入的显示大小写（`default` 始终为小写）。
- 当前配置文件记录在 `~/.ytup/config.json`；各配置文件缓存的身份信息（`accountEmail`、`channelId`、`channelTitle`、`channelHandle`）与上传默认值存放在 `~/.ytup/profiles/<name>/profile.json`。所有读取操作绝不创建目录或文件，保障 `--dry-run` 和 `auth status` 的零写入承诺。

### 简介编辑器安全与等待行为

交互式简介编辑器依次解析 `$VISUAL`、`$EDITOR`，Windows 回退到记事本（其他系统依次回退到 `nano` 和 `vi`）。临时文件位于用户临时目录并在读取后删除。为防止本地二进制劫持（例如在项目目录中植入恶意的 `cmd.exe` 或 `notepad.exe`），记事本和 `cmd.exe` 均通过系统绝对路径并配合 `NoDefaultCurrentDirectoryInExePath` 启动，`nano`/`vi` 仅从绝对 `PATH` 项中解析。如果编辑器在 2 秒内即退出（如未带 `--wait` 的 VS Code 或多标签页记事本），`ytup` 会等待用户按下 Enter 键后再读取文件内容。

### 取消机制（`ConsoleCancellation`）

Ctrl+C 和 SIGTERM 通过共享的 `CancellationToken` 取消交互提示、编辑器等待、浏览器登录等待和 API 调用，同时恢复终端光标并以退出代码 `130` 安静退出（若上传已开始则打印续传提示）。500 ms 内的第二次 Ctrl+C 会去抖忽略，之后的再次按键将立即退出。

- `ConsoleCancellation` 使用 `PosixSignalRegistration`，并禁用了 System.CommandLine 内置的终止处理器（`ProcessTerminationTimeout = null`），因为命令运行期间收到第二次信号会引发未处理异常。
- 所有交互提示均使用 Spectre.Console 的 `PromptAsync(prompt, cancellationToken)`，避免同步 `Prompt` 阻塞线程导致无法取消。
- 在 Windows 上，简介编辑器在独立进程组中启动，防止按 Ctrl+C 时针对 `code.cmd` 等批处理包装编辑器弹出 `cmd.exe` 的 `"Terminate batch job (Y/N)?"` 提示。

## 机器可读的 `--json` 与限定范围的 `--dry-run`

- **限定范围的 `--dry-run`**：仅附加在需要预览文件、状态或 YouTube 变更的写入类命令上（`upload`、`update`、`auth init`、`auth logout`、`auth remove`、`defaults set`、`defaults clear`），不附加在只读命令（`auth status`、`auth list`、`defaults show`、`validate`、`schema`）、`auth login` 和 `auth switch` 上。非写入核心检查辅助方法（`PrivateFile.PreviewRemoveGroupAndOtherAccess`、`ClientSecretsInstaller.InspectPermissions`、`ClientSecretsInstaller.PreviewInvalidatedSignIns`、`ProfileStore.PreviewDeleteProfile`、`ProtectedTokenDataStore.CountAll`/`CountOrphans`）确保试运行预览与实际写入共用完全一致的逻辑，同时不修改 `~/.ytup` 且不联系 Google。
- **机器可读的 `--json`**：除 `schema` 外所有命令均支持。强类型 DTO 记录（`src/YouTubeUpload.Cli/Json/CliJsonModels.cs`）通过源生成的 `CliJsonContext`（camelCase、`WhenWritingNull`、带缩进）直接序列化到原始 `CliEnvironment.Output`（stdout），使 Spectre 表格、提示和进度条完全不污染 stdout。解析失败和异常会输出经过脱敏的 `CliJsonErrorResponse` 封装（包含 `command`、`ok: false`、`exitCode`、`error` 以及可选的 `hint`/`videoId`/`step`/`issues`），同时保留精确的退出代码（`0`、`1`、`2`、`3`、`130`）。任何 JSON DTO 都不包含机密或令牌。

## 测试

所有自动化测试均基于替身实现完全离线运行——没有任何测试会真实登录或访问 YouTube：

- **`.NET`（`dotnet test`，通过 `global.json` 在 Microsoft.Testing.Platform 上运行 xUnit v3）**：覆盖 JSON 解析与相对路径解析、合并优先级、全部验证规则、架构漂移检测（`SchemaTests`）、权限范围规划与满足判断、`UploadOrchestrator` 和 `UpdateOrchestrator` 基于伪造 `IYouTubeClient` 的步骤顺序/差异/续传/状态保留、受保护令牌存储、配置文件命名与大小写保留解析、按配置文件隔离的令牌/状态/客户端、缓存身份、`ytup defaults`、`auth init` 权限收紧与选择性令牌失效、`InputFileGuard`（末尾点号/空格、8.3 短文件名、目录联接、符号链接、硬链接、配置文件保护）、OAuth `state` 校验与 PKCE 结构、机密脱敏、包 README 与图标检查（`PackageReadmeTests`、`PackageIconTests`、`NpmPackageTests`），以及涵盖 `auth`、`defaults`、`upload`、`update`、`--json`、限定范围 `--dry-run`、引导式提示、退出代码与取消机制的端到端 CLI 测试。
- **npm 启动器（`node --test "npm/tests/*.test.mjs"`）**：覆盖平台/libc 解析、缺少可选依赖项时的诊断提示、退出代码透传以及信号处理。
- **AI 代理技能（`node --test "tests/skills/*.test.mjs"` + Vally）**：覆盖跨代理清单一致性、版本同步（`sync-skill-versions.mjs`）、严格 1024×1024 PNG 块校验、各技能工作流与安全契约、相对链接解析、Vally 静态规范与引用检查（`.github/scripts/lint-skills.mjs`），以及严格的 Vally 能力评测校验（`skills/*/evals/*/eval.yaml`）。
- **文档网站（`website/`）**：`npm --prefix website test` 验证 Markdown 链接/提示框/选项卡/Mermaid/表格转换及按语言隔离的字体选择；`astro check` 验证 TypeScript/Astro 类型；`verify-build.mjs` 验证所有生成的路由、分区重定向、托管架构字节一致性、`/llms*.txt` 输出、纯浅色渲染、字体隔离和站内标题锚点。

CI 会在 Windows、macOS 和 Ubuntu 上并行运行 .NET 与 npm 测试套件，以及三平台打包后的 NuGet 和 npm 冒烟测试；真实浏览器登录和实际 YouTube 上传则保留为手动端到端检查。
