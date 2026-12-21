# 与 AI 代理配合使用

通过标准 skills CLI 或代理原生的插件市场、插件与扩展工作流，安装并使用四个 [`ytup` AI 代理技能](../../../skills/README.zh-cn.md)（`ytup-setup`、`ytup-prepare`、`ytup-upload` 和 `ytup-update`）。每个代理仅选择一种安装方式，避免重复安装技能。

> **说明：** 这些技能调用 `ytup` CLI（`ytup`、`npx -y @ytup/cli` 或 `dnx ytup --`）。可以使用 `npm install --global @ytup/cli`（Node.js 22+）或 `dotnet tool install --global ytup`（.NET 10 SDK+）全局安装 `ytup`，也可以让技能按需直接运行。

## 可用技能与工作流

四个技能将 YouTube 发布生命周期拆分为专注且带安全门控的阶段（`ytup-setup` → `ytup-prepare` → `ytup-upload` → `ytup-update`）：

| 技能 | 工作流 | 安全边界 |
| --- | --- | --- |
| [`ytup-setup`](../../../skills/ytup-setup/README.zh-cn.md) | 检测或安装 `ytup`，引导 Google Cloud 桌面端 OAuth 配置，管理配置文件与 `ytup defaults`，并排查身份验证或权限警告。 | 将浏览器登录交由用户完成；绝不读取或打印 `~/.ytup`；使用 `--dry-run --json` 预览变更。 |
| [`ytup-prepare`](../../../skills/ytup-prepare/README.zh-cn.md) | 根据脚本、笔记或 `.srt`/`.vtt` 字幕起草并验证 `video.json`、`description*.md`、章节、标签、字幕以及多语言 `localizations`。 | 纯本地执行，消耗 0 YouTube API 配额。 |
| [`ytup-upload`](../../../skills/ytup-upload/README.zh-cn.md) | 核对目标配置文件与频道，预览步骤、权限范围和配额，并上传、定时发布、续传或重新上传视频。 | 在传入 `--yes` 正式执行前，必须先基于 `upload --dry-run --no-input --json` 获得用户明确批准。 |
| [`ytup-update`](../../../skills/ytup-update/README.zh-cn.md) | 检查已上传视频，预览变更前后差异和配额消耗，并更新元数据、本地化内容、缩略图、字幕、播放列表或可见性。 | 在传入 `--yes` 正式执行前，必须先基于 `update --dry-run --no-input --json` 获得用户明确批准。 |

目录布局与本地技能验证命令详见 [`skills/README.zh-cn.md`](../../../skills/README.zh-cn.md) 和[存储库概览](../../../README.zh-cn.md#ai-代理技能)。

## 使用 skills CLI 安装

在需要使用这些技能的项目目录下运行标准 [skills 安装器](https://github.com/vercel-labs/skills)。需要 Node.js 和 npm；`npx` 会按需运行安装器。

针对 GitHub Copilot：

```sh
npx skills add justinyoo/ytup --skill '*' --agent github-copilot
```

该命令默认安装到当前项目。加上 `-g` 可跨项目进行用户级安装，也可以将 `'*'` 替换为具体技能名（例如 `ytup-prepare`）。

针对其他编程代理，使用相同命令并从安装器的[支持代理列表](https://github.com/vercel-labs/skills/blob/main/README.md#supported-agents)中传入对应的 `--agent` 标识符。

### 使用本地检出

如需从本地克隆而非远程存储库安装技能，在存储库根目录运行：

```sh
npx skills add . --skill '*' --agent github-copilot
```

相同的 `--agent` 参数同样适用于本地安装。修改技能时始终在 `skills/` 目录下编辑，不要修改安装器托管的副本。仅克隆存储库并不会自动为代理安装技能。

## 通过插件市场与插件安装

本合集的插件/扩展标识符为 **`ytup`**，其插件市场标识符同样为 **`ytup`**。Copilot 插件市场还为每个技能单独提供了以技能名命名的独立插件（`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`）；skills CLI 同样支持选择单个技能安装。

使用具备相应插件支持的新版代理，并仔细核对信任提示。组织策略可能会限制自定义插件市场或本地插件。本存储库中的清单仅定义自身的分发源，并不意味着已上架任何厂商的公共插件市场。

### GitHub Copilot CLI

直接从 GitHub 安装完整合集：

```sh
copilot plugin install justinyoo/ytup
```

或者将本存储库注册为插件市场，浏览并安装合集：

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin marketplace browse ytup
copilot plugin install ytup@ytup
```

如果改为安装单个技能，可通过已注册的插件市场安装：

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

将 `<skill-name>` 替换为已列出的名称：`ytup-setup`、`ytup-prepare`、`ytup-upload` 或 `ytup-update`。每个 `skills/<skill-name>/plugin.json` 都指向该目录下的 `SKILL.md`。二选一安装完整合集 `ytup@ytup` 或单个插件，避免重复安装。

使用 `copilot plugin list` 查看已安装的插件。以上均为终端命令；在交互式 Copilot CLI 会话中，等效命令以 `/plugin` 开头。详见 [Copilot 插件安装指南](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/plugins-finding-installing)。

### Claude Code CLI

在交互式 Claude Code 会话中添加插件市场并安装合集插件：

```text
/plugin marketplace add justinyoo/ytup
/plugin install ytup@ytup
```

打开 `/plugin` 查看已安装的插件及其作用域。按安装器提示重新加载，或开启新会话。插件技能带有命名空间，例如：

```text
/ytup:ytup-prepare 根据 en.srt 为 talk.mp4 起草 video.json 和 description.md。
```

该插件市场定义于 [`.claude-plugin/marketplace.json`](../../../.claude-plugin/marketplace.json)。详见 [Claude Code 插件市场安装指南](https://code.claude.com/docs/en/discover-plugins)。

### Codex CLI 与 ChatGPT 桌面端

在终端中注册存储库插件市场：

```sh
codex plugin marketplace add justinyoo/ytup
codex plugin marketplace list
```

在交互式 Codex CLI 会话中运行 `/plugins`，选择 **ytup YouTube Skills** 插件市场并安装 **ytup**，随后开启新会话即可使用内置技能。

如果在 ChatGPT 桌面端的 Codex 中打开本地检出，[`.agents/plugins/marketplace.json`](../../../.agents/plugins/marketplace.json) 会提供存储库级插件市场。添加或更改本地插件市场后重启应用，然后在 **Plugins** 中选择并安装该合集。存储库/个人插件市场的可用性取决于界面形态与工作区策略，与公共插件目录相互独立。

参见 OpenAI 的[插件市场配置参考](https://developers.openai.com/plugins/build/plugins#add-a-marketplace-from-the-cli)和[插件安装指南](https://learn.chatgpt.com/docs/plugins)。Codex IDE 扩展不支持原生插件，该场景下需使用 skills 安装器。

### Cursor

Cursor 支持本存储库根目录的 [Agent Plugin 清单](../../../plugin.json)及 [`.cursor-plugin/marketplace.json`](../../../.cursor-plugin/marketplace.json)。官方文档中的原生插件市场流程通过界面完成：

1. 在 Teams 或 Enterprise 方案中，打开 **Dashboard > Plugins > Team Marketplaces > Add Marketplace**，选择 **Import from Repo**。
2. 输入 `https://github.com/justinyoo/ytup`，核对 **ytup** 并配置插件市场访问权限（Enterprise 方案可能需要管理员操作）。
3. 在 Cursor 中打开 **Customize**，在团队插件市场中找到 **ytup** 并选择 **Install**。

如无团队插件市场而需本地使用，将本存储库的插件文件放入 `<home>/.cursor/plugins/local/ytup/`，保持 `plugin.json` 和 `skills/` 位于该目录根层级。重启 Cursor 或执行 **Developer: Reload Window**，然后在 **Customize** 中查看。这需要组织允许导入本地插件；若本地或团队插件均不可用，可使用 skills CLI。

详见 [Cursor 插件与市场指南](https://cursor.com/docs/plugins)。

### Gemini CLI

Gemini 通过 [`gemini-extension.json`](../../../gemini-extension.json) 将该合集打包为扩展。在具备 Git 环境的终端中运行：

```sh
gemini extensions install https://github.com/justinyoo/ytup
```

安装完成后重启 Gemini CLI，在交互式会话中使用 `/extensions list` 查看 **ytup**。`gemini extensions install` 等扩展管理命令需在终端中运行，而非在交互式会话内部运行。详见 [Gemini CLI 扩展参考](https://geminicli.com/docs/extensions/reference/)。

### 从本地检出试用原生插件

对于 Copilot CLI、Claude Code 和 Codex，在存储库根目录执行各自的**添加插件市场**命令时将 `justinyoo/ytup` 替换为 `.`，然后按相同的市场流程安装即可。对于 Gemini，运行 `gemini extensions install .`。Cursor 的本地插件目录流程见上文。

## 机器可读文档（`/llms.txt`）

在未安装 `ytup` 技能的 AI 代理或大语言模型中工作时，可直接指向随文档网站一同发布的 [`llmstxt.org`](https://llmstxt.org/) 托管端点：

- **`https://justinyoo.github.io/ytup/llms.txt`** — 文档集的结构化索引以及托管 JSON Schema URL
- **`https://justinyoo.github.io/ytup/llms-full.txt`** — 合并为单个 Markdown 上下文文件的完整 `ytup` 文档
- **`https://justinyoo.github.io/ytup/llms-small.txt`** — 面向较小上下文窗口的精简版文档
- **`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`** — 用于编写和验证 `video.json` 的托管 JSON Schema
