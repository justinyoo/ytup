# ytup Upload

English | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## What this skill is for

Safely upload, schedule, resume, or restart a YouTube video using `ytup upload`. The workflow verifies the active profile and channel, presents the structured `--dry-run --no-input --json` plan (steps, OAuth scopes, quota, visibility), requires explicit user approval before running with `--yes`, and guides resume recovery if a step fails.

See [SKILL.md](SKILL.md) for the full workflow, quota details, and safety boundaries.

## Install with GitHub Copilot CLI

With GitHub Copilot CLI installed, run these commands in your terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-upload@ytup
```

If you already registered the `justinyoo/ytup` marketplace, skip the first command. If you installed the complete `ytup@ytup` collection, this skill is already included.

For other agents, installation methods, and local checkouts, see [Using with AI agents](../../docs/guides/ai-agent-skills.md).

## Usage

In a GitHub Copilot CLI session, try:

```text
/ytup-upload Preview and upload talk.mp4 with video.json to my "work" profile.
```
