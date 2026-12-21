# ytup AI 代理技能

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | 简体中文 | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

本目录包含四个专注的代理技能（Agent Skills），引导 AI 编程代理使用 `--no-input`、限定范围的 `--dry-run` 和机器可读的 `--json` 输出完成 `ytup` 工作流，同时严格禁止访问 `~/.ytup` 中的凭据文件。

## 典型工作流

```mermaid
flowchart LR
    A["<b>ytup-setup</b><br/>OAuth、配置文件与默认值"] --> B["<b>ytup-prepare</b><br/>video.json 与本地验证<br/>（纯本地，0 配额）"]
    B --> C["<b>ytup-upload</b><br/>试运行 -> 批准 -> 上传"]
    C --> D["<b>ytup-update</b><br/>线上差异 -> 批准 -> 编辑"]
```

## 可用技能

| 技能 | 工作流 | 覆盖命令 | 安全边界 |
| --- | --- | --- | --- |
| [`ytup-setup`](ytup-setup/README.zh-cn.md)（[`SKILL.md`](ytup-setup/SKILL.md)） | 检测或安装 `ytup`（`ytup`、`npx -y @ytup/cli`、`dnx ytup --`），引导 Google Cloud 桌面端 OAuth 配置，管理配置文件与 `ytup defaults`，并排查身份验证或权限警告。 | `auth *`、`defaults *` | 将浏览器登录交由用户完成；绝不读取或打印 `~/.ytup`；使用 `--dry-run --json` 预览变更。 |
| [`ytup-prepare`](ytup-prepare/README.zh-cn.md)（[`SKILL.md`](ytup-prepare/SKILL.md)） | 根据脚本、笔记或 `.srt`/`.vtt` 字幕起草并迭代验证 `video.json`、`description*.md`、章节、标签、字幕以及多语言 `localizations`。 | `validate`、`schema`、`upload --dry-run` | 纯本地执行，消耗 0 API 配额——可放心反复迭代。 |
| [`ytup-upload`](ytup-upload/README.zh-cn.md)（[`SKILL.md`](ytup-upload/SKILL.md)） | 核对目标 `--profile` 与频道，预览步骤、权限范围和配额，并上传、定时发布、续传或重新上传视频。 | `auth status`、`upload` | 在传入 `--yes` 正式执行前，必须先基于 `upload --dry-run --no-input --json` 获得用户明确确认。 |
| [`ytup-update`](ytup-update/README.zh-cn.md)（[`SKILL.md`](ytup-update/SKILL.md)） | 检查已上传视频，预览逐字段变更前后差异和配额消耗，并更新元数据、`localizations`、缩略图、字幕、播放列表或可见性。 | `auth status`、`update` | 在传入 `--yes` 正式执行前，必须先基于 `update --dry-run --no-input --json` 获得用户明确确认。 |

## 通过 GitHub Copilot CLI 安装

将 `justinyoo/ytup` 添加为插件市场并安装完整合集插件：

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

或者浏览并安装单个技能插件：

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

二选一安装完整合集 `ytup@ytup` 或单个插件，避免重复安装。有关 `npx skills`、本地检出，以及在 **Claude Code**、**Codex CLI / ChatGPT 桌面端**、**Cursor** 和 **Gemini CLI** 中的原生安装方式，参见[与 AI 代理配合使用](../docs/zh-cn/guides/ai-agent-skills.md)。

## 目录结构

```text
skills/
├── README.md               # 本概览文件
└── <skill-name>/
    ├── SKILL.md            # 权威代理指令（YAML frontmatter + 工作流）
    ├── README.md           # 面向使用者的概览、Copilot CLI 安装与用法提示词
    ├── plugin.json         # 单个 Copilot 插件清单（"skills": "./"）
    ├── references/         # 供独立安装使用的自包含参考文档
    ├── evals/<skill-name>/ # Vally 能力评测规范（eval.yaml）
    ├── thumbnail.svg       # 可编辑的 1024x1024 缩略图源文件
    └── thumbnail.png       # 经严格校验的 1024x1024 PNG 缩略图
```

每个技能目录都是自包含的，使单个插件可以独立安装并满足 Vally 的 `valid-refs` 规范校验。跨代理合集清单（`plugin.json`、`marketplace.json`、`.claude-plugin/`、`.agents/plugins/`、`.codex-plugin/`、`.cursor-plugin/` 和 `gemini-extension.json`）位于存储库根目录。

## 本地验证

```sh
# 清单一致性、PNG 块合规性、CI 基线与链接策略测试
node --test "tests/skills/*.test.mjs"

# 可选：Vally 静态规范、引用与评测规范检查
npm ci --prefix .github/tools/vally --ignore-scripts
node .github/scripts/lint-skills.mjs skills
for spec in skills/*/evals/*/eval.yaml; do
  .github/tools/vally/node_modules/.bin/vally lint --eval-spec "$spec" --strict
done
```

完整的存储库构建与测试说明参见 [CONTRIBUTING.md](../CONTRIBUTING.md) 和 [README.zh-cn.md](../README.zh-cn.md)。
