# <img src="assets/icon.svg" alt="" width="32" height="32" align="absmiddle" /> ytup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | 简体中文 | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

[![npm 版本](https://img.shields.io/npm/v/%40ytup%2Fcli?logo=npm&label=npm)](https://www.npmjs.com/package/@ytup/cli)
[![npm 下载量](https://img.shields.io/npm/d18m/%40ytup%2Fcli?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/@ytup/cli)
[![NuGet 版本](https://img.shields.io/nuget/v/ytup?logo=nuget&label=NuGet)](https://www.nuget.org/packages/ytup)
[![NuGet 下载量](https://img.shields.io/nuget/dt/ytup?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/ytup)
[![GitHub Stars](https://img.shields.io/github/stars/justinyoo/ytup?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/ytup)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

`ytup` 是一个基于 .NET 11 的命令行工具，可直接从终端上传、更新和发布 YouTube 视频，无需在 YouTube Studio 中逐项点击操作。支持三种使用方式：

- **交互模式**：运行 `ytup upload` 或 `ytup update`，按提示输入信息；视频简介会自动在默认编辑器中打开。
- **命令行选项**：通过命令行参数传入标题、标签、本地化元数据、缩略图、字幕、播放列表以及隐私状态或定时发布设置。
- **JSON 元数据**：将元数据保存在 JSON 文件中，借助 JSON Schema 在 VS Code 中获得自动补全与验证。

每次上传都会先按 YouTube 限制完成本地验证，先以**私享**（`private`）状态上传，再依次附加缩略图、字幕和播放列表，最后才改为公开、不公开列出或设置定时发布。如果中途发生失败，视频会保持私享状态；重新运行同一命令即可从中断处继续，包括中断的文件上传。此外，还可以使用 `ytup update` 编辑已上传的视频，并通过具名**配置文件**（`auth login --profile`、`auth switch --profile`、`auth list`）以及按配置文件区分的上传默认值（`ytup defaults`）管理多个 Google 账号和 YouTube 频道。

## 文档快捷链接

- [文档网站](https://justinyoo.github.io/ytup/zh-cn/) — 支持搜索的 Astro Starlight 站点，提供同步安装选项卡、[托管 JSON Schema](https://justinyoo.github.io/ytup/schemas/ytup.schema.json) 以及 [`/llms.txt`](https://justinyoo.github.io/ytup/llms.txt)
- [文档中心](docs/zh-cn/README.md) — GitHub 上完整的 Diátaxis 文档索引（快速入门、指南、参考、架构）
- [Google Cloud 配置](docs/zh-cn/getting-started/google-cloud-setup.md) — 创建并安装 OAuth 客户端、排查登录问题或撤销访问权限
- [命令与选项](docs/zh-cn/reference/commands.md) — 各命令选项表（`auth`、`defaults`、`upload`、`update`、`validate`、`schema`）、通用选项、环境变量与退出代码
- [脚本与自动化](docs/zh-cn/guides/automation.md) — `--no-input`、`--yes`、限定范围的 `--dry-run` 以及机器可读的 `--json` 示例
- [与 AI 代理配合使用](docs/zh-cn/guides/ai-agent-skills.md) — 在 GitHub Copilot CLI、Claude Code、Codex、Cursor 和 Gemini CLI 中安装并使用 `ytup` AI 代理技能
- [架构与安全](docs/zh-cn/architecture/overview.md) — 存储库设计、上传/更新流程、[安全设计](docs/zh-cn/architecture/security.md)与[发布流水线](docs/zh-cn/architecture/distribution-and-release.md)
- [参与贡献](CONTRIBUTING.md) — 构建、测试、打包、锁定文件、技能检查与架构重新生成

## 环境要求

- **运行时（二选一）**：
  - [Node.js 22 LTS](https://nodejs.org/) 或更高版本（用于 npm）：支持 Windows、macOS 以及基于 glibc 的 Linux（如 Debian 或 Ubuntu，`x64`/`arm64`）。
  - [.NET 10 SDK](https://dotnet.microsoft.com/download) 或更高版本（用于 NuGet）：平台专用包（Windows、macOS 和基于 glibc 的 Linux 上的 `x64`/`arm64`）为独立可执行包，无需单独安装 .NET 11 运行时。其他平台（包括 Alpine Linux 的 musl）会回退到依赖框架的包，需要 .NET 11 或更高版本运行时。
- 从源码构建需要 .NET 11 SDK。
- 拥有 YouTube 频道的 Google 账号，以及自主管理的 Google Cloud 项目（参见 [Google Cloud 配置](docs/zh-cn/getting-started/google-cloud-setup.md)）。

## 安装

### 使用 npm（Node.js 22+）

从 [npmjs.com](https://www.npmjs.com/package/@ytup/cli) 全局安装 `@ytup/cli`，即可使用 `ytup` 命令：

```bash
npm install --global @ytup/cli
ytup --help
```

- 更新：`npm update --global @ytup/cli`；卸载：`npm uninstall --global @ytup/cli`。
- 无需安装即可运行：`npx -y @ytup/cli --help`（参见[无需安装直接运行](docs/zh-cn/getting-started/installation.md#无需安装直接运行)）。
- npm 通过 `optionalDependencies`（`@ytup/*`）仅安装匹配当前操作系统和 CPU 的独立原生二进制文件，且不执行任何 `postinstall` 脚本。

### 使用 .NET（.NET 10 SDK+）

从 [nuget.org](https://www.nuget.org/packages/ytup) 将 `ytup` 安装为 .NET 全局工具：

```bash
dotnet tool install --global ytup
ytup --help
```

- 更新：`dotnet tool update --global ytup`；卸载：`dotnet tool uninstall --global ytup`。
- 无需安装即可运行（.NET 10 SDK 或更高版本）：`dnx ytup -- --help`（参见[无需安装直接运行](docs/zh-cn/getting-started/installation.md#无需安装直接运行)）。
- 如果 Shell 找不到 `ytup`，打开新终端并确认 `~/.dotnet/tools` 已加入 `PATH`。
- 如需测试本地克隆的构建产物而非 nuget.org 上的发布版，打包后可使用 `dnx ytup --source ./artifacts/packages --prerelease -- --help` 运行（本地 `dotnet tool` 与 npm 冒烟测试详见[参与贡献](CONTRIBUTING.md)）。

两种安装方式共用同一个配置文件夹（`~/.ytup`），登录状态、配置文件、上传默认值和已保存的进度都会自动沿用。如果同时安装了两者，实际运行的 `ytup` 由 `PATH` 顺序决定。

## 快速开始

```bash
# 先试用示例：无需 Google Cloud 配置或登录
ytup upload --meta samples/video.json --dry-run

# 一次性设置：创建桌面应用 OAuth 客户端（docs/zh-cn/getting-started/google-cloud-setup.md），然后执行
ytup auth init
ytup auth login

# 上传本地视频，其余信息由 ytup 交互询问
ytup upload --video my-video.mp4

# 编辑已上传视频的元数据、本地化内容、缩略图、字幕、播放列表或可见性
ytup update --video-id https://youtu.be/<video-id> --title "Updated title" --dry-run
```

- `upload --dry-run` 既不需要客户端密钥也不需要登录：即使 `YTUP_HOME` 为空，也会打印执行计划、以退出代码 `0` 结束，并且不会向配置文件夹写入任何内容。相反，`update --dry-run` 需要登录以读取视频当前值，再展示变更差异。变更类 `auth`（`init`、`logout`、`remove`）和 `defaults`（`set`、`clear`）命令同样支持 `--dry-run`；代理和脚本工作流可以传入 `--json` 获取机器可读输出（参见[脚本与自动化](docs/zh-cn/guides/automation.md)）。
- `ytup upload --video my-video.mp4` 会以交互方式上传本地视频，而不是示例视频。示例中包含自定义缩略图，而自定义缩略图需要[已验证频道](https://www.youtube.com/verify)；在未验证的频道上运行时，流程会在缩略图步骤停止并保持视频为私享状态。

## AI 代理技能

`ytup` 在 [`skills/`](skills/) 目录下随附了四个专注的 AI 代理技能，使用 `--no-input`、`--dry-run` 和 `--json` 引导编程代理完成 OAuth 与配置文件设置、本地元数据编写、带试运行门控的安全上传以及线上视频更新。

| 技能 | 说明 |
| --- | --- |
| [`ytup-setup`](skills/ytup-setup/README.zh-cn.md) | 检测或安装 `ytup`，引导 Google Cloud 桌面端 OAuth 配置，管理配置文件与按配置文件区分的上传默认值，并排查身份验证问题。 |
| [`ytup-prepare`](skills/ytup-prepare/README.zh-cn.md) | 以零 API 配额在本地起草并验证 `video.json`、`description*.md`、章节、标签、字幕及多语言 `localizations`。 |
| [`ytup-upload`](skills/ytup-upload/README.zh-cn.md) | 核对目标配置文件与频道，通过 `upload --dry-run --json` 预览计划，在获得明确批准后上传、定时发布或续传视频。 |
| [`ytup-update`](skills/ytup-update/README.zh-cn.md) | 通过 `update --dry-run --json` 预览变更前后差异与配额消耗，在获得明确批准后编辑已上传的 YouTube 视频。 |

### 通过 GitHub Copilot CLI 安装

将本存储库添加为插件市场并安装完整的 `ytup` 合集插件：

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

或者浏览并安装单个技能插件（`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`）：

```sh
copilot plugin marketplace browse ytup
copilot plugin install ytup-prepare@ytup
```

二选一安装完整合集（`ytup@ytup`）或单个插件，避免重复安装。有关 `npx skills`、本地检出，以及在 **Claude Code**、**Codex CLI / ChatGPT 桌面端**、**Cursor** 和 **Gemini CLI** 中的原生安装方式，参见[与 AI 代理配合使用](docs/zh-cn/guides/ai-agent-skills.md)。

## 安全性

- **OAuth 与最小权限原则**：使用带 PKCE（S256）的桌面应用客户端、验证 `state` 的 `127.0.0.1` 本地回环重定向以及 5 分钟超时限制。默认情况下，`auth login` 请求 `youtube.force-ssl`、`openid` 和 `email`，使上传、频道信息显示、字幕、播放列表和发布功能可在一次登录内全部就绪。传入 `--upload-only` 则仅请求 `youtube.upload`、`youtube.readonly`、`openid` 和 `email`，用于私享上传和缩略图设置。`ytup` 从不请求 `youtube` 或 `youtubepartner`。
- **令牌与文件保护**：令牌、上传进度、配置文件设置和 `client_secret.json` 均存储在 `~/.ytup` 中（Windows 使用 DPAPI，其他系统使用 `0700` 目录下的 `0600` 文件）。即使启用 `--verbose` 也不会输出任何机密；所有输入文件都会按类型白名单及配置文件夹排除规则校验。
- 详情参见[安全设计](docs/zh-cn/architecture/security.md)，退出登录或移除授权参见[撤销访问权限](docs/zh-cn/getting-started/google-cloud-setup.md#撤销访问权限)。

## 许可证

[MIT](LICENSE)
