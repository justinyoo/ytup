# ytup AI agent skills

English | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

This directory contains four focused Agent Skills that guide AI coding agents through `ytup` workflows using `--no-input`, scoped `--dry-run`, and machine-readable `--json` output, while keeping credentials in `~/.ytup` strictly off-limits.

## Typical workflow

```mermaid
flowchart LR
    A["<b>ytup-setup</b><br/>OAuth, profiles, defaults"] --> B["<b>ytup-prepare</b><br/>video.json & validation<br/>(local, 0 quota)"]
    B --> C["<b>ytup-upload</b><br/>dry-run -> approval -> upload"]
    C --> D["<b>ytup-update</b><br/>live diff -> approval -> edit"]
```

## Available skills

| Skill | Workflow | Commands covered | Safety boundary |
| --- | --- | --- | --- |
| [`ytup-setup`](ytup-setup/README.md) ([`SKILL.md`](ytup-setup/SKILL.md)) | Detect or install `ytup` (`ytup`, `npx -y @ytup/cli`, `dnx ytup --`), guide Google Cloud Desktop OAuth setup, manage profiles and `ytup defaults`, and troubleshoot authentication or permission warnings. | `auth *`, `defaults *` | Hands off browser sign-in to the user; never reads or prints `~/.ytup`; previews mutations with `--dry-run --json`. |
| [`ytup-prepare`](ytup-prepare/README.md) ([`SKILL.md`](ytup-prepare/SKILL.md)) | Draft and iteratively validate `video.json`, `description*.md`, chapters, tags, captions, and multilingual `localizations` from scripts, notes, or `.srt`/`.vtt` captions. | `validate`, `schema`, `upload --dry-run` | Local-only, zero API quota — safe for free iteration. |
| [`ytup-upload`](ytup-upload/README.md) ([`SKILL.md`](ytup-upload/SKILL.md)) | Verify the target `--profile` and channel, preview steps/scopes/quota, and upload, schedule, resume, or restart a video. | `auth status`, `upload` | Requires explicit user confirmation on `upload --dry-run --no-input --json` before running with `--yes`. |
| [`ytup-update`](ytup-update/README.md) ([`SKILL.md`](ytup-update/SKILL.md)) | Inspect an uploaded video, preview the field-by-field before/after diff and quota cost, and update metadata, `localizations`, thumbnail, captions, playlists, or visibility. | `auth status`, `update` | Requires explicit user confirmation on `update --dry-run --no-input --json` before running with `--yes`. |

## Install with GitHub Copilot CLI

Add `justinyoo/ytup` as a marketplace and install the complete collection plugin:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

Or browse and install an individual skill plugin:

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

Choose either the complete `ytup@ytup` collection or individual plugins to avoid duplicate installations. For `npx skills`, local checkouts, and native installation in **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor**, and **Gemini CLI**, see [Using with AI agents](../docs/guides/ai-agent-skills.md).

## Directory structure

```text
skills/
├── README.md               # This overview
└── <skill-name>/
    ├── SKILL.md            # Authoritative agent instructions (YAML frontmatter + workflow)
    ├── README.md           # Human-facing overview, Copilot CLI install, and usage prompt
    ├── plugin.json         # Individual Copilot plugin manifest ("skills": "./")
    ├── references/         # Self-contained reference docs for standalone installation
    ├── evals/<skill-name>/ # Vally capability eval specification (eval.yaml)
    ├── thumbnail.svg       # Editable 1024x1024 thumbnail source
    └── thumbnail.png       # Strictly validated 1024x1024 PNG thumbnail
```

Each skill directory is self-contained so individual plugin installs work standalone and satisfy Vally's `valid-refs` specification check. Cross-agent collection manifests (`plugin.json`, `marketplace.json`, `.claude-plugin/`, `.agents/plugins/`, `.codex-plugin/`, `.cursor-plugin/`, and `gemini-extension.json`) live at the repository root.

## Local validation

```sh
# Manifest parity, PNG chunk compliance, CI baseline, and link-policy tests
node --test "tests/skills/*.test.mjs"

# Optional static Vally specification, reference, and eval-spec lint
npm ci --prefix .github/tools/vally --ignore-scripts
node .github/scripts/lint-skills.mjs skills
for spec in skills/*/evals/*/eval.yaml; do
  .github/tools/vally/node_modules/.bin/vally lint --eval-spec "$spec" --strict
done
```

See [CONTRIBUTING.md](../CONTRIBUTING.md) and [README.md](../README.md) for full repository build and test instructions.
