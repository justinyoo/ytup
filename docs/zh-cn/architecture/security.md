# 安全设计

阐述 `ytup` 的安全架构，涵盖 OAuth PKCE 与 `state` 校验、最小权限范围、受保护的令牌与状态存储、机密脱敏以及 `InputFileGuard`。

该设计专门针对在同类 YouTube 上传 CLI（如 `porjo/youtubeuploader` 和 `eat-pray-ai/yutu`）安全评审中发现的问题进行防护。

## OAuth

- **PKCE 与离线刷新**：使用 `Google.Apis.Auth` 的 `PkceGoogleAuthorizationCodeFlow`，启用 PKCE（`S256`）、`access_type=offline`、`prompt=consent`（确保稳定签发刷新令牌）以及用于增量授权的 `include_granted_scopes=true`。
- **仅限本地回环的重定向**：绑定字面重定向 URI `http://127.0.0.1:<port>/authorize/`（采用 `LocalServerCodeReceiver` 与 `CallbackUriChooserStrategy.ForceLoopbackIp`）。已在 Windows 上验证 `HttpListener`（`http.sys`）仅监听 `127.0.0.1` 并拒绝局域网连接；在 macOS 和 Linux 上托管监听器同样绑定字面本地回环地址。
- **显式 `state` 校验**：`Google.Apis.Auth` 的已安装应用流程默认不设置也不校验 `state`。`ytup` 对代码接收器进行封装，使用 `RandomNumberGenerator` 生成 256 位密码学随机 `state`，并以恒定时间比较拒绝 `state` 不匹配的回调。
- **有限等待与取消支持**：浏览器登录默认等待 5 分钟（`--timeout` 支持 10 至 3,600 秒），并响应 Ctrl+C 取消。
- **强制要求桌面应用客户端**：要求提供 Google **桌面应用（Desktop app）** OAuth 客户端 JSON，拒绝 **Web 应用（Web application）** 客户端文件。
- **手动打开浏览器回退**：当无法自动拉起浏览器时，输出授权 URL（不含任何机密）供手动打开。

## 最小权限原则

- **默认登录（`ytup auth login`）**：请求 `https://www.googleapis.com/auth/youtube.force-ssl` 及 OIDC 账号身份范围（`openid` 和 `https://www.googleapis.com/auth/userinfo.email`）。单一 YouTube 权限范围即可覆盖视频上传、`ytup update` 编辑、设置缩略图、读取频道身份（`channels.list`，1 单位）、管理字幕与播放列表以及发布或定时发布，避免出现冗余的 `youtube.readonly` 复选框。账号邮箱在本地从 `id_token` 解析，不产生额外网络请求。
- **可选的窄权限范围（`ytup auth login --upload-only`）**：请求 `https://www.googleapis.com/auth/youtube.upload` 以及只读账号与频道识别范围（`https://www.googleapis.com/auth/youtube.readonly`、`openid`、`email`），满足私享上传、自定义缩略图以及不含字幕检查的 `update --dry-run`。
- **按步骤跟踪权限范围**：`upload` 和 `update` 精确跟踪每一步所需的权限范围（读取为 `youtube.readonly`，`videos.insert` 和 `thumbnails.set` 为 `youtube.upload`，`videos.update`、字幕和播放列表为 `youtube.force-ssl`），并将 `youtube.force-ssl` 视为同时满足 `youtube.upload` 与 `youtube.readonly`。窄范围的 `--upload-only` 令牌和旧版 `youtube.upload` 令牌可持续用于私享上传，仅当某个步骤确实需要更广权限时才增量升级。
- **绝不请求宽泛权限**：`ytup` 从不请求 `youtube` 或 `youtubepartner`。
- **同意屏幕复选框校验**：由于 Google 同意屏幕允许用户取消勾选单项权限范围，`ytup` 会在登录后校验已授予的范围；若缺少必需权限范围则明确失败（可选的身份范围则会优雅降级并发出警告）。
- **非交互安全保障**：在 `--no-input` 模式下（或无 TTY 环境中），`ytup` 绝不会打开浏览器，而是直接以退出代码 `3` 失败。

## 令牌与状态存储

- **统一跨平台配置文件夹**：所有文件统一存放在 `~/.ytup`（Windows 为 `%USERPROFILE%/.ytup`，macOS 和 Linux 为 `$HOME/.ytup`），而非各操作系统路径迥异的 `%APPDATA%`/`XDG_CONFIG_HOME`，使文档与脚本保持一致。可通过绝对路径环境变量 `YTUP_HOME` 覆盖。
- **受保护的令牌**：通过自定义 `IDataStore` 存储在 `tokens/` 下，以规范化的配置文件名为键（早期未启用配置文件的登录自动映射为 `default`，无需迁移）。在 Windows 上使用 Windows DPAPI（`CurrentUser`，附带基于 `AppName` 派生的熵值）加密；在 macOS 和 Linux 上在 `0700` 目录中以 `0600` 权限原子写入（临时文件 + 重命名）。绝不向当前工作目录写入任何文件，也从不使用 Google 默认的 `FileDataStore`。
- **配置文件设置与默认值**：`~/.ytup/config.json`（当前配置文件）和 `~/.ytup/profiles/<name>/profile.json`（缓存的身份与上传默认值）在 Unix 上均以 `0600` 权限原子写入 `0700` 目录。读取操作绝不创建任何文件或目录。
- **OAuth 客户端文件（`client_secret.json`）**：
  - 共享默认路径：`~/.ytup/client_secret.json`；可选的按配置文件覆盖路径：`~/.ytup/profiles/<name>/client_secret.json`。
  - 解析优先级：`--client-secret` > `YTUP_CLIENT_SECRET` > 配置文件独立文件 > 共享文件。
  - `ytup auth init` 一次性读取下载的 JSON（上限 64 KB），验证其为桌面应用客户端，以原子方式写入字节（`0600` 临时文件 + 重命名），并在未指定 `--keep` 时删除原下载文件。省略文件参数时，自动提供下载目录（Windows 已知 Downloads 文件夹、`XDG_DOWNLOAD_DIR` 或 `~/Downloads`）中最新的 `client_secret*.json`。
  - 客户端文件保持明文 JSON 格式（Google 客户端库的要求；桌面应用客户端密钥本身不属于机密凭据）。Windows 依赖用户配置文件 ACL 保护；macOS 和 Linux 上 `auth init` 会移除该文件、配置文件目录以及 `~/.ytup` 的组和其他用户权限。若使用了自定义 `YTUP_HOME`，仅当该目录只包含 `ytup` 自身条目（`client_secret.json`、`config.json`、`profiles`、`tokens`、`state`、`.DS_Store`）时，`auth init` 才会收紧目录权限，否则仅发出警告，避免误改共享目录权限。
  - 使用不同客户端 ID 替换已安装客户端时需要确认或传入 `--force`，且仅删除绑定到该客户端的本地登录状态（保留使用独立客户端的其他配置文件令牌）。同一客户端 ID 轮换密钥时保留现有登录状态。
  - 当组或其他用户可读取已解析的客户端密钥文件或其安装目录时，`ytup auth status` 会发出警告。
- **可迁移文件夹**：DPAPI 熵值由 `AppName` 派生，文件名中也不嵌入文件夹路径，因此在同一台机器的同一用户账号下通过 `YTUP_HOME` 移动 `~/.ytup` 后，现有登录状态与已保存进度仍然可读。

## 输出不含机密

- 即使启用 `--verbose`，也绝不会打印、记录或向 `--json` 输出序列化令牌、授权码或客户端密钥。
- Google 客户端库日志记录器始终保持默认的 `NullLogger`（避免调试级授权码日志和错误级可续传上传会话 URI 转储）。绝不转储 HTTP 请求或响应正文。
- `client_secret.json` 或令牌存储的解析错误只返回通用错误消息，不回显可能包含机密值的解析器细节。
- 所有错误输出——包括终端文本与 `--json` 错误封装——都会经过 `SecretRedactor` 纵深防御处理，对形似访问令牌、刷新令牌、授权码或客户端密钥的值执行脱敏遮蔽。

## 输入文件

所有用户提供的输入文件（视频、缩略图、字幕、简介文件、元数据 JSON）均通过 `InputFileGuard` 打开：

- **扩展名白名单**：同时对用户传入路径和解析后的最终路径应用按类型区分的白名单检查（绝不使用黑名单）。
- **已打开句柄身份校验**：打开文件后，`InputFileGuard` 会识别**实际打开的文件**——在 Windows 上结合 `GetFinalPathNameByHandleW` 以及卷序列号和 128 位文件 ID（使用 `FileIdInfo` 调用 `GetFileInformationByHandleEx`，支持 ReFS 与 Dev Drive）；在 Linux 上通过 `/proc/self/fd`；在 macOS 及其他 Unix 系统上解析符号链接。
- **排除配置文件夹**：拒绝任何解析到当前生效 `client_secret.json` 或 `~/.ytup` 内部文件（`config.json`、`profiles/`、`tokens/`、`state/`）的输入。基于已打开句柄校验可有效防御末尾点号/空格、Windows 8.3 短文件名（`YOUTUB~1.JSO`）、符号链接、目录联接以及 Windows 上的硬链接。
- **TOCTOU 缓解与魔数校验**：上传过程直接从同一个已打开句柄读取（仅允许读取共享），缩略图必须带有有效的 JPEG 或 PNG 文件签名；如果视频的大小或最后修改时间在验证后发生变化，上传步骤将立即中止。
