# ytup Setup

English | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## What this skill is for

Detect or install `ytup`, walk through Google Cloud Desktop OAuth setup, manage multi-account/channel profiles and per-profile upload defaults (`ytup defaults`), and troubleshoot authentication or file permission issues without exposing credentials in `~/.ytup`.

See [SKILL.md](SKILL.md) for the full workflow, `--json`/`--dry-run` commands, and safety boundaries.

## Install with GitHub Copilot CLI

With GitHub Copilot CLI installed, run these commands in your terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-setup@ytup
```

If you already registered the `justinyoo/ytup` marketplace, skip the first command. If you installed the complete `ytup@ytup` collection, this skill is already included.

For other agents, installation methods, and local checkouts, see [Using with AI agents](../../docs/guides/ai-agent-skills.md).

## Usage

In a GitHub Copilot CLI session, try:

```text
/ytup-setup Check my ytup installation and auth status, then help me configure upload defaults for my "work" profile.
```
