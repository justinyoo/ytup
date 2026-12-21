# Google Cloud 配置

`ytup` 通过自主创建的 Google OAuth 客户端在 YouTube 频道上上传和更新视频。这是一项一次性配置，只需几分钟即可完成。

*Google Cloud 控制台步骤上次核对时间：2026 年 12 月 14 日。*

## 创建 OAuth 客户端

1. 打开 [Google Cloud 控制台](https://console.cloud.google.com/)，新建或选择一个项目（无需启用结算）。
2. 打开 [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com) 页面，确认顶部已选中目标项目，然后选择**启用（Enable）**。
3. 打开 [Google Auth Platform](https://console.cloud.google.com/auth/overview)（OAuth 同意屏幕），选择**开始使用（Get started）**并创建应用：
   - **应用信息（App information）**：填写应用名称（如 `ytup`），并将个人邮箱设为用户支持电子邮件。
   - **目标对象（Audience）**：选择**外部（External）**。
   - **联系信息（Contact information）**：填写个人邮箱。

   同意《Google API 服务用户数据政策》，然后选择**创建（Create）**。无需在**数据访问权限（Data access）**页面手动添加范围——`ytup` 会在登录时仅请求所需权限。
4. 在[目标对象（Audience）](https://console.cloud.google.com/auth/audience)页面，保持发布状态为**测试中（Testing）**，不要选择**发布应用（Publish app）**。在**测试用户（Test users）**下选择**添加用户（Add users）**，添加拥有目标频道的 Google 账号（以及计划用作其他配置文件的所有 Google 账号）。
5. 在[客户端（Clients）](https://console.cloud.google.com/auth/clients)页面，选择**创建客户端（Create client）**，应用类型选择**桌面应用（Desktop app）**，输入名称后选择**创建（Create）**。

   **在弹出的对话框中选择下载 JSON（Download JSON）。** Google 仅在创建客户端时显示客户端密钥，此后无法再次下载该文件。如果不小心关闭了对话框，删除该客户端并重新创建一个即可。

> **说明：** 保持**测试中（Testing）**状态可将登录范围限制在已列出的测试用户内，并免去 Google 针对敏感 YouTube 权限范围（`youtube.upload`、`youtube.readonly`、`youtube.force-ssl`）的 OAuth 审核流程。对于处于“测试中”状态的外部应用，Google 会在 **7 天**后使刷新令牌过期（收到提示时重新运行 `ytup auth login` 即可）。如需避免 7 天过期，可使用**内部（Internal）**目标对象（仅限 Google Workspace 账号），或在不提交审核的情况下选择**发布应用**（用户上限 100 人）——这样刷新令牌不再每 7 天过期，但任何持有该客户端文件的 Google 账号都可尝试登录，且仍会显示“应用未经过验证”警告。

## 安装客户端密钥

使用 `ytup auth init` 安装已下载的 JSON 文件：

```bash
ytup auth init
```

`ytup` 会在下载文件夹中查找最新的 `client_secret*.json` 并请求确认。确认后会校验文件是否属于**桌面应用**客户端，将其保存为 `~/.ytup/client_secret.json`（Windows 为 `%USERPROFILE%/.ytup/client_secret.json`），并删除原下载文件。在 macOS 和 Linux 上，只有当前用户可读取该文件和目录（权限分别为 `0600` 和 `0700`）。

- **安装指定文件**：运行 `ytup auth init path/to/client_secret.json`。添加 `--keep` 可保留原下载文件，添加 `--dry-run` 可预览将发生的变更。
- **修复手动复制文件的权限**：不带文件参数运行 `ytup auth init`。当其他用户能够读取该文件时，`ytup auth status` 会发出警告。
- **自定义路径**：通过 `--client-secret <path>` 或设置环境变量 `YTUP_CLIENT_SECRET` 将客户端文件放在其他位置，或将 `YTUP_HOME` 设为绝对路径以迁移整个配置文件夹。
- **替换现有客户端**：安装不同的客户端 ID 时会请求确认（或传入 `--force`），并删除受影响的本地登录状态（新客户端无法刷新旧令牌）。仅轮换同一客户端 ID 的密钥时会保留现有登录状态。

## 登录

登录并核对已连接的 Google 账号和 YouTube 频道：

```bash
ytup auth login
ytup auth status
```

- 首次登录且未指定 `--profile` 时，`ytup` 会提示输入配置文件名称（默认为 `default`）并将其设为当前配置文件。
- 浏览器会自动打开 Google 登录页（若未自动打开，`ytup` 会输出 URL 供手动打开）。Google 会提示“尚未验证此应用”——对于自建的“测试中”应用属于正常现象，选择**继续（Continue）**即可。
- 如果该 Google 账号管理多个频道（如品牌账号），Google 会询问要授权哪个频道，选择对应此配置文件的频道即可。
- 默认情况下，`ytup` 请求 `youtube.force-ssl`（*查看、修改和永久删除您的 YouTube 视频、评分、评论和字幕*）以及 `openid` 和 `email`，覆盖视频上传、`ytup update`、缩略图、频道显示、字幕、播放列表以及发布或定时发布。
- 如需将权限限制为仅限私享上传与缩略图（外加不含字幕检查的只读 `update --dry-run`），运行 `ytup auth login --upload-only`，仅请求 `youtube.upload`、`youtube.readonly`、`openid` 和 `email`。授权时保留所请求的复选框处于选中状态。
- 通过 `ytup auth status` 确认配置结果：**OAuth client** 应显示 `Desktop app client`，**Signed in** 应显示 `yes`，**Account** 和 **Channel** 应显示已登录的账号与频道。

## 多账号与多频道

默认情况下，单个 Google Cloud 项目和共享的 `~/.ytup/client_secret.json` 即可供所有配置文件共用：

1. 在[目标对象（Audience）](https://console.cloud.google.com/auth/audience)页面，将每个新增的 Google 账号添加到**测试用户（Test users）**下（如果新增频道是已添加 Google 账号名下的品牌账号，则可跳过此步）。
2. 使用具名配置文件（kebab-case 命名）登录，并在 Google 同意屏幕上选择对应频道：

   ```bash
   ytup auth login --profile work --switch
   ytup auth list
   ```

命名规则、切换配置文件及按配置文件设置上传默认值详见[配置文件与上传默认值](../guides/profiles-and-defaults.md)。

### 可选的按配置文件独立 OAuth 客户端

YouTube Data API 配额按 Google Cloud 项目计算（默认每日 10,000 个配额单位，另加每日 100 次 `videos.insert` 调用）。如果某个配置文件需要独立的 Google Cloud 项目或配额，可下载对应的桌面应用 OAuth JSON 并仅为该配置文件安装：

```bash
ytup auth init path/to/work_client_secret.json --profile work
ytup auth login --profile work
```

`ytup` 会将其保存至 `~/.ytup/profiles/work/client_secret.json`（macOS 和 Linux 权限为 `0600`），仅用于 `work`；其他配置文件仍继续使用共享的 `~/.ytup/client_secret.json`。替换共享客户端仅删除使用共享客户端的配置文件的本地登录状态；替换某配置文件独立的客户端也只删除该配置文件的本地登录状态。

## 在另一台计算机上使用 ytup

仅将 `client_secret.json`（以及按配置文件保存的 `profiles/<name>/client_secret.json` 文件）复制到另一台计算机，使用 `ytup auth init <file>`（或配合 `--profile <name>`）安装后运行 `ytup auth login`。不要复制 `tokens` 文件夹：每台计算机应保持独立的登录状态，而且在 Windows 上，令牌只能由创建它的计算机上的同一用户账号解密。

## 故障排查

<details>
<summary>登录时访问受阻（账号不在测试用户列表中）</summary>

外部应用处于**测试中（Testing）**状态时，只有列出的测试用户可以登录。打开[目标对象（Audience）](https://console.cloud.google.com/auth/audience)页面，在**测试用户（Test users）**中添加拥有频道的 Google 账号，然后重新运行 `ytup auth login`。

</details>

<details>
<summary>登录状态在 7 天后过期（<code>invalid_grant</code>）</summary>

外部应用处于**测试中**状态时，Google 会在 7 天后使刷新令牌过期。重新运行 `ytup auth login`（按需加上 `--profile <name>` 或 `--upload-only`）即可恢复登录。

</details>

<details>
<summary>出现“Google 尚未验证此应用”警告</summary>

对于处于**测试中**状态的自建 OAuth 应用，这是预期行为。选择**继续（Continue）**即可完成登录。

</details>

<details>
<summary>登录后缺少所需权限</summary>

Google 同意屏幕允许取消勾选单项权限。如果 `ytup` 报告未授予某项权限，重新运行 `ytup auth login` 并保持所有请求的复选框处于选中状态。

</details>

<details>
<summary>Web 应用（Web application）客户端被拒绝</summary>

`ytup` 要求使用**桌面应用（Desktop app）**客户端，会拒绝 **Web 应用（Web application）**类型的文件。前往[客户端（Clients）](https://console.cloud.google.com/auth/clients)页面创建**桌面应用**客户端，并通过 `ytup auth init <file>` 安装其 JSON 文件。

</details>

<details>
<summary>在点击“下载 JSON”前关闭了客户端对话框</summary>

Google 仅显示一次客户端密钥。在[客户端（Clients）](https://console.cloud.google.com/auth/clients)页面删除该客户端，新建一个**桌面应用**客户端，并在弹出的对话框中选择**下载 JSON（Download JSON）**。

</details>

<details>
<summary>警告其他用户可读取 <code>client_secret.json</code>（macOS 和 Linux）</summary>

不带文件参数运行 `ytup auth init`（配置文件独立客户端则运行 `ytup auth init --profile <name>`）以修复已安装文件和目录的权限；如果是通过 `--client-secret` 或 `YTUP_CLIENT_SECRET` 保存在其他路径的文件，运行 `chmod 600 <path>`。

</details>

<details>
<summary>执行 <code>ytup auth switch</code> 后仍使用了错误的配置文件</summary>

Shell 中的环境变量 `YTUP_PROFILE` 会覆盖 `config.json` 中保存的当前配置文件。运行 `ytup auth list` 或 `ytup auth status` 检查是否存在生效中的环境覆盖，然后取消设置或更新 `YTUP_PROFILE`。

</details>

<details>
<summary>已安装的 <code>client_secret.json</code> 未生效</summary>

Shell 中的环境变量 `YTUP_CLIENT_SECRET` 会覆盖配置文件独立客户端和共享已安装客户端文件。运行 `ytup auth status` 查看实际解析来源，如需使用已安装文件则取消设置 `YTUP_CLIENT_SECRET`。

</details>

## 撤销访问权限

按需选择清理范围——从退出单个配置文件到清除全部本地 `ytup` 状态：

| 范围 | 操作 | 移除内容 | 保留内容 |
| --- | --- | --- | --- |
| 当前或指定配置文件 | `ytup auth logout [--profile <name>]` | Google OAuth 授权 + 该配置文件令牌 | 上传默认值、进度、OAuth 客户端 |
| 所有已登录的配置文件 | `ytup auth logout --all` | 所有 Google 授权 + 所有配置文件令牌 | 上传默认值、进度、OAuth 客户端 |
| 永久移除配置文件 | `ytup auth remove --profile <name>` | 授权、令牌、默认值、进度、该配置文件独立客户端 | 其他配置文件、共享 OAuth 客户端 |
| 在 Google 账号端撤销 | [myaccount.google.com/connections](https://myaccount.google.com/connections) | Google 端的应用授权 | 本地 `~/.ytup` 文件 |
| 完全重置本地状态 | 删除 `~/.ytup`（Windows 为 `%USERPROFILE%/.ytup`） | 所有本地令牌、配置文件、默认值和客户端文件 | 已上传的 YouTube 视频 |

```bash
# 退出当前配置文件（或指定具名配置文件）
ytup auth logout
ytup auth logout --profile work

# 一次性退出所有已登录的配置文件
ytup auth logout --all

# 永久移除配置文件及其本地目录
ytup auth remove --profile work
```

为任意 `logout` 或 `remove` 命令加上 `--dry-run` 即可在不修改任何内容的情况下预览结果；传入 `--no-revoke` 可仅删除本地文件而不联系 Google。

> **注意：** 删除 `~/.ytup`（Windows 为 `%USERPROFILE%/.ytup`）会永久清除所有本地令牌、配置文件、上传默认值、已保存的续传进度以及已安装的 `client_secret.json` 文件。如果先删除了本地令牌并希望同时在 Google 端撤销 OAuth 授权，前往 [myaccount.google.com/connections](https://myaccount.google.com/connections) 移除该应用。
