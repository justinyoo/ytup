# ytup Update

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | 简体中文 | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 技能用途

使用 `ytup update` 编辑已上传 YouTube 视频的元数据、`localizations`（合并或移除）、自定义缩略图、字幕轨道（`captions.insert` / `captions.update`）、播放列表以及可见性或定时发布设置。工作流始终先通过 `--dry-run --no-input --json` 预览变更前后差异与配额估算，获得明确确认后再应用变更。

完整工作流、API 限制以及安全边界详见 [SKILL.md](SKILL.md)。

## 通过 GitHub Copilot CLI 安装

在已安装 GitHub Copilot CLI 的终端中运行以下命令：

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-update@ytup
```

如果已注册 `justinyoo/ytup` 插件市场，可跳过第一条命令；如果已安装完整的 `ytup@ytup` 合集，则已包含本技能。

其他代理、安装方式及本地检出说明参见[与 AI 代理配合使用](../../docs/zh-cn/guides/ai-agent-skills.md)。

## 用法

在 GitHub Copilot CLI 会话中，可尝试输入：

```text
/ytup-update 预览使用修改后的韩语标题和字幕 ko-fixed.srt 更新 https://youtu.be/dQw4w9WgXcQ，展示变更差异并在确认后应用。
```
