# ytup Setup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | 简体中文 | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 技能用途

检测或安装 `ytup`，分步引导 Google Cloud 桌面端 OAuth 配置，管理多账号/频道配置文件以及按配置文件区分的上传默认值（`ytup defaults`），并在不暴露 `~/.ytup` 凭据的前提下排查身份验证或文件权限问题。

完整工作流、`--json`/`--dry-run` 命令以及安全边界详见 [SKILL.md](SKILL.md)。

## 通过 GitHub Copilot CLI 安装

在已安装 GitHub Copilot CLI 的终端中运行以下命令：

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-setup@ytup
```

如果已注册 `justinyoo/ytup` 插件市场，可跳过第一条命令；如果已安装完整的 `ytup@ytup` 合集，则已包含本技能。

其他代理、安装方式及本地检出说明参见[与 AI 代理配合使用](../../docs/zh-cn/guides/ai-agent-skills.md)。

## 用法

在 GitHub Copilot CLI 会话中，可尝试输入：

```text
/ytup-setup 检查我的 ytup 安装和登录状态，然后协助为 "work" 配置文件设置上传默认值。
```
