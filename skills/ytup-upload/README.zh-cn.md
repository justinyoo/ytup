# ytup Upload

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | 简体中文 | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 技能用途

使用 `ytup upload` 安全地上传、定时发布、续传或重新上传 YouTube 视频。工作流会先核对当前配置文件和频道，展示结构化的 `--dry-run --no-input --json` 执行计划（步骤、OAuth 权限范围、配额、可见性），在获得用户明确批准后才以 `--yes` 执行，并在步骤失败时引导断点续传恢复。

完整工作流、配额详情以及安全边界详见 [SKILL.md](SKILL.md)。

## 通过 GitHub Copilot CLI 安装

在已安装 GitHub Copilot CLI 的终端中运行以下命令：

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-upload@ytup
```

如果已注册 `justinyoo/ytup` 插件市场，可跳过第一条命令；如果已安装完整的 `ytup@ytup` 合集，则已包含本技能。

其他代理、安装方式及本地检出说明参见[与 AI 代理配合使用](../../docs/zh-cn/guides/ai-agent-skills.md)。

## 用法

在 GitHub Copilot CLI 会话中，可尝试输入：

```text
/ytup-upload 使用 video.json 预览并将 talk.mp4 上传到 "work" 配置文件。
```
