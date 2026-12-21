# Localizations

English | [한국어](README.ko.md)

## What this skill is for

Repository-internal copy of the `localizations` skill adapted from [`justinyoo/skills`](https://github.com/justinyoo/skills/tree/main/skills/localizations) for `ytup`. It localizes `ytup`'s root `README.md`, `docs/`, `skills/**/README.md`, and `website/` landing copy into all locales defined in `rules/`, tracking SHA-256 source baselines under `.github/localization-state/<locale>.json`.

See [SKILL.md](SKILL.md) for the `ytup` path mapping, workflow, and quality gates.

## Upstream installation (GitHub Copilot CLI)

To install the original upstream skill globally from `justinyoo/skills`:

```sh
copilot plugin marketplace add justinyoo/skills
copilot plugin install localizations@justinyoo-skills
```

For other agents, installation methods, and local checkouts, see the [Skills installation guide](https://github.com/justinyoo/skills/blob/main/docs/skills-installation-guide.md).

## Usage

In a GitHub Copilot CLI session, try:

```text
/localizations Localize this project's README.md and docs directory into all supported locales.
```
