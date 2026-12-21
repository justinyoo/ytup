# Using with AI agents

Install and use the four [`ytup` AI agent skills](../../skills/README.md) (`ytup-setup`, `ytup-prepare`, `ytup-upload`, and `ytup-update`) with the standard skills CLI or your agent's native marketplace, plugin, or extension workflow. Choose one installation method per agent to avoid duplicate skill installations.

> **Note:** The skills invoke the `ytup` CLI (`ytup`, `npx -y @ytup/cli`, or `dnx ytup --`). You can install `ytup` globally with `npm install --global @ytup/cli` (Node.js 22+) or `dotnet tool install --global ytup` (.NET 10 SDK+), or let the skills run it on demand.

## Available skills and workflow

The four skills split the YouTube publishing lifecycle into focused, safety-gated stages (`ytup-setup` → `ytup-prepare` → `ytup-upload` → `ytup-update`):

| Skill | Workflow | Safety boundary |
| --- | --- | --- |
| [`ytup-setup`](../../skills/ytup-setup/README.md) | Detect or install `ytup`, guide Google Cloud Desktop OAuth setup, manage profiles and `ytup defaults`, and troubleshoot auth or permission warnings. | Hands off browser sign-in to the user; never reads or prints `~/.ytup`; previews mutations with `--dry-run --json`. |
| [`ytup-prepare`](../../skills/ytup-prepare/README.md) | Draft and validate `video.json`, `description*.md`, chapters, tags, captions, and multilingual `localizations` from scripts, notes, or `.srt`/`.vtt` captions. | Local-only, zero YouTube API quota. |
| [`ytup-upload`](../../skills/ytup-upload/README.md) | Verify target profile and channel, preview steps/scopes/quota, and upload, schedule, resume, or restart a video. | Requires explicit user approval on `upload --dry-run --no-input --json` before running with `--yes`. |
| [`ytup-update`](../../skills/ytup-update/README.md) | Inspect an uploaded video, preview the before/after diff and quota cost, and update metadata, localizations, thumbnail, captions, playlists, or visibility. | Requires explicit user approval on `update --dry-run --no-input --json` before running with `--yes`. |

See [`skills/README.md`](../../skills/README.md) and the [repository overview](../../README.md#ai-agent-skills) for directory layout and local skill validation commands.

## Install with the skills CLI

From the project where you want to use these skills, run the standard [skills installer](https://github.com/vercel-labs/skills). Node.js and npm are required; `npx` runs the installer on demand.

For GitHub Copilot:

```sh
npx skills add justinyoo/ytup --skill '*' --agent github-copilot
```

This command installs into the current project by default. Add `-g` for a user-wide installation across projects, or replace `'*'` with a specific skill name such as `ytup-prepare`.

For other coding agents, use the same command with the appropriate `--agent` identifier from the installer's [supported agents list](https://github.com/vercel-labs/skills/blob/main/README.md#supported-agents).

### Using a local checkout

To install the skills from a local clone rather than the remote repository, run from the repository root:

```sh
npx skills add . --skill '*' --agent github-copilot
```

The same `--agent` selection applies to local installations. Always author changes under `skills/`, not in installer-managed copies. Cloning the repository alone does not install the skills for an agent.

## Install through marketplaces and plugins

The collection's plugin/extension identifier is **`ytup`**. Its marketplace identifier is also **`ytup`**. Copilot's marketplace additionally offers each skill as an individual plugin named after the skill (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`); the skills CLI also supports selecting individual skills.

Use a current agent version with the relevant plugin support, and review its trust prompts. Organization policies may restrict custom marketplaces or local plugins. The manifests in this repository define its own distribution sources; they do not imply a listing in any vendor's public marketplace.

### GitHub Copilot CLI

Install the complete collection directly from GitHub:

```sh
copilot plugin install justinyoo/ytup
```

Alternatively, register this repository as a marketplace, browse it, and install the collection:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin marketplace browse ytup
copilot plugin install ytup@ytup
```

To install individual skills instead, use the registered marketplace:

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

Replace `<skill-name>` with a listed name: `ytup-setup`, `ytup-prepare`, `ytup-upload`, or `ytup-update`. Each `skills/<skill-name>/plugin.json` points to that directory's `SKILL.md`. Choose either the complete `ytup@ytup` collection or individual plugins to avoid duplicate installations.

Use `copilot plugin list` to inspect installed plugins. These are terminal commands; inside an interactive Copilot CLI session, the equivalent commands begin with `/plugin`. See [Copilot's plugin installation guide](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/plugins-finding-installing).

### Claude Code CLI

Inside an interactive Claude Code session, add the marketplace and install its collection plugin:

```text
/plugin marketplace add justinyoo/ytup
/plugin install ytup@ytup
```

Open `/plugin` to review the installed plugin and its scope. Follow any reload instruction shown by the installer, or start a new session. Plugin skills are namespaced. For example:

```text
/ytup:ytup-prepare Draft video.json and description.md from en.srt for talk.mp4.
```

The marketplace is defined in [`.claude-plugin/marketplace.json`](../../.claude-plugin/marketplace.json). See [Claude Code's marketplace installation guide](https://code.claude.com/docs/en/discover-plugins).

### Codex CLI and ChatGPT desktop

Register the repository marketplace from the terminal:

```sh
codex plugin marketplace add justinyoo/ytup
codex plugin marketplace list
```

In an interactive Codex CLI session, run `/plugins`, select the **ytup YouTube Skills** marketplace, and install **ytup**. Start a new session to use its bundled skills.

For a local checkout opened in Codex in the ChatGPT desktop app, [`.agents/plugins/marketplace.json`](../../.agents/plugins/marketplace.json) supplies the repo-scoped marketplace. Restart the app after adding or changing the local marketplace, then select it in **Plugins** and install the collection. Repo/personal marketplace availability depends on the surface and workspace policy; this is separate from the public plugin directory.

See OpenAI's [marketplace setup reference](https://developers.openai.com/plugins/build/plugins#add-a-marketplace-from-the-cli) and [plugin installation guide](https://learn.chatgpt.com/docs/plugins). Native plugins are not available in the Codex IDE extension; use the skills installer for that workflow.

### Cursor

Cursor supports this repository's root [Agent Plugin manifest](../../plugin.json) and [`.cursor-plugin/marketplace.json`](../../.cursor-plugin/marketplace.json). Its documented native marketplace flow uses the UI:

1. On a Teams or Enterprise plan, open **Dashboard > Plugins > Team Marketplaces > Add Marketplace** and choose **Import from Repo**.
2. Enter `https://github.com/justinyoo/ytup`, review **ytup**, and configure marketplace access. Enterprise may require an administrator.
3. In Cursor, open **Customize**, find **ytup** in the team marketplace, and select **Install**.

For local use without a team marketplace, place the repository's plugin files under `<home>/.cursor/plugins/local/ytup/`, keeping `plugin.json` and `skills/` at that directory's root. Restart Cursor or run **Developer: Reload Window**, then inspect **Customize**. This requires local plugin imports to be allowed by your organization. The skills CLI is another option when local or team plugins are unavailable.

See [Cursor's plugin and marketplace guide](https://cursor.com/docs/plugins).

### Gemini CLI

Gemini packages the collection as an extension using [`gemini-extension.json`](../../gemini-extension.json). From a terminal, with Git available:

```sh
gemini extensions install https://github.com/justinyoo/ytup
```

Restart Gemini CLI after installation, then use `/extensions list` in the interactive session to inspect **ytup**. Extension management commands such as `gemini extensions install` run in the terminal, not inside the interactive session. See [Gemini CLI's extension reference](https://geminicli.com/docs/extensions/reference/).

### Trying native plugins from a local checkout

For Copilot CLI, Claude Code, and Codex, replace `justinyoo/ytup` with `.` in their **marketplace add** command while working at this repository's root, then install through the same marketplace flow. For Gemini, use `gemini extensions install .`. Cursor's local-plugin directory flow is described above.

## Machine-readable documentation (`/llms.txt`)

When working with an AI agent or LLM that does not have the `ytup` skills installed, you can point it directly to the hosted [`llmstxt.org`](https://llmstxt.org/) endpoints published with the documentation website:

- **`https://justinyoo.github.io/ytup/llms.txt`** — structured index of documentation sets and the hosted JSON Schema URL
- **`https://justinyoo.github.io/ytup/llms-full.txt`** — complete `ytup` documentation combined into a single Markdown context file
- **`https://justinyoo.github.io/ytup/llms-small.txt`** — abridged documentation for smaller context windows
- **`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`** — hosted JSON Schema for `video.json` authoring and validation

