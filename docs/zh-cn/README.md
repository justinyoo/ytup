# ytup 文档

[English](../README.md) | [한국어](../ko-kr/README.md) | [日本語](../ja-jp/README.md) | 简体中文 | [Español](../es-es/README.md) | [Português (Brasil)](../pt-br/README.md)

`ytup` 文档按 Diátaxis 框架组织：先完成入门配置，按任务导向的指南开展工作，在参考文档中查阅精确的命令与架构规则，或深入了解架构与安全设计。

## 快速入门

- [快速开始](getting-started/quickstart.md) — 使用 `--dry-run` 预览上传计划、安装 OAuth 客户端、登录并完成首次上传或更新
- [安装指南](getting-started/installation.md) — 通过 npm 或 .NET 安装、无需安装直接运行（`npx` / `dnx`）或从源码构建
- [Google Cloud 配置](getting-started/google-cloud-setup.md) — 创建并安装桌面应用 OAuth 客户端、配置多账号、排查登录问题或撤销访问权限

## 指南

- [上传视频](guides/uploading.md) — 交互式提示、CLI 选项、JSON 元数据、断点续传与 `--restart`
- [更新已上传的视频](guides/updating.md) — 通过变更前后差异预览编辑元数据、本地化内容、缩略图、字幕、播放列表和可见性
- [管理播放列表](guides/playlists.md) — 列出、查看、创建和更新播放列表，并添加、移除或调整列表中的视频顺序
- [配置文件与上传默认值](guides/profiles-and-defaults.md) — 借助按配置文件复用的默认值管理多个 Google 账号与 YouTube 频道
- [多语言标题与简介](guides/localizations.md) — 编写、合并、更新和移除多语言本地化元数据
- [脚本与自动化](guides/automation.md) — `--no-input`、`--yes`、限定范围的 `--dry-run`、机器可读的 `--json` 输出以及退出代码
- [与 AI 代理配合使用](guides/ai-agent-skills.md) — 在 GitHub Copilot CLI、Claude Code、Codex、Cursor 和 Gemini CLI 中安装并使用 `ytup` 代理技能

## 参考

- [命令与选项](reference/commands.md) — 各命令选项表（`auth`、`defaults`、`upload`、`update`、`playlist`、`validate`、`schema`）、通用选项、环境变量、选项排序与退出代码
- [JSON 元数据与架构](reference/metadata-schema.md) — 元数据文件结构、字段合并优先级、路径解析与 VS Code 架构自动补全
- [YouTube API 限制与配额](reference/limits-and-quota.md) — 验证规则、标签与简介注意事项、字幕限制、每日配额与 OAuth 范围表以及 API 限制

## 架构与安全

- [架构概览](architecture/overview.md) — 存储库组件（`.NET`、`npm/`、`skills/`、`website/`）、上传与更新流水线、取消机制、续传状态、`--json`/`--dry-run` 设计与测试
- [安全设计](architecture/security.md) — OAuth PKCE 与 `state` 校验、最小权限原则、DPAPI/`0600` 存储、机密脱敏与 `InputFileGuard`
- [分发与发布](architecture/distribution-and-release.md) — 供应链安全、NuGet RID 与 npm 原生打包、CI/CD、可信发布（Trusted Publishing）与多代理技能分发
