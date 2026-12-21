# ytup Prepare

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | 简体中文 | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 技能用途

根据脚本、笔记或 `.srt`/`.vtt` 字幕在本地起草并验证 `video.json`、`description.md`、章节时间戳、标签、字幕和多语言 `localizations`——零 YouTube API 配额消耗——直到 `ytup validate` 和 `ytup upload --dry-run --no-input --json` 全部通过。

完整工作流、YouTube 验证规则以及安全边界详见 [SKILL.md](SKILL.md)。

## 通过 GitHub Copilot CLI 安装

在已安装 GitHub Copilot CLI 的终端中运行以下命令：

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-prepare@ytup
```

如果已注册 `justinyoo/ytup` 插件市场，可跳过第一条命令；如果已安装完整的 `ytup@ytup` 合集，则已包含本技能。

其他代理、安装方式及本地检出说明参见[与 AI 代理配合使用](../../docs/zh-cn/guides/ai-agent-skills.md)。

## 用法

在 GitHub Copilot CLI 会话中，可尝试输入：

```text
/ytup-prepare 根据 en.srt 为 keynote.mp4 起草 video.json、description.md 和韩语本地化内容，并持续验证直到 upload --dry-run 零错误通过。
```
