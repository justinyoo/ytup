# ytup Prepare

English | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## What this skill is for

Draft and validate `video.json`, `description.md`, chapter timestamps, tags, captions, and multilingual `localizations` from scripts, notes, or `.srt`/`.vtt` captions — locally, with zero YouTube API quota — until `ytup validate` and `ytup upload --dry-run --no-input --json` pass cleanly.

See [SKILL.md](SKILL.md) for the full workflow, YouTube validation rules, and safety boundaries.

## Install with GitHub Copilot CLI

With GitHub Copilot CLI installed, run these commands in your terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-prepare@ytup
```

If you already registered the `justinyoo/ytup` marketplace, skip the first command. If you installed the complete `ytup@ytup` collection, this skill is already included.

For other agents, installation methods, and local checkouts, see [Using with AI agents](../../docs/guides/ai-agent-skills.md).

## Usage

In a GitHub Copilot CLI session, try:

```text
/ytup-prepare Draft video.json, description.md, and Korean localization from en.srt for keynote.mp4, then validate until upload --dry-run passes with zero errors.
```
