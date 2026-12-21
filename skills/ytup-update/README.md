# ytup Update

English | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## What this skill is for

Edit an already-uploaded YouTube video's metadata, `localizations` (merge or remove), custom thumbnail, caption tracks (`captions.insert` / `captions.update`), playlists, or visibility/schedule using `ytup update`. The workflow always previews the before/after diff and quota estimate with `--dry-run --no-input --json` before requesting explicit confirmation to apply.

See [SKILL.md](SKILL.md) for the full workflow, API constraints, and safety boundaries.

## Install with GitHub Copilot CLI

With GitHub Copilot CLI installed, run these commands in your terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-update@ytup
```

If you already registered the `justinyoo/ytup` marketplace, skip the first command. If you installed the complete `ytup@ytup` collection, this skill is already included.

For other agents, installation methods, and local checkouts, see [Using with AI agents](../../docs/guides/ai-agent-skills.md).

## Usage

In a GitHub Copilot CLI session, try:

```text
/ytup-update Preview updating https://youtu.be/dQw4w9WgXcQ with a revised Korean title and caption ko-fixed.srt, show the diff, and apply after I confirm.
```
