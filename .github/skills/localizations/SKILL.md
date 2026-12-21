---
name: localizations
description: A repository-internal skill adapted from justinyoo/skills that localizes ytup documentation, READMEs, skill READMEs, and website landing copy into all supported locales with SHA-256 baseline tracking.
metadata:
  version: "1.1.2-ytup"
  upstream: "https://github.com/justinyoo/skills/tree/main/skills/localizations"
---

<!-- Adapted from justinyoo/skills (skills/localizations), copyright (c) 2026 Justin Yoo. SPDX-License-Identifier: MIT. -->

# Localize `ytup` contents into given locales

A skill that localizes `ytup` documentation and READMEs into all supported locales defined under `rules/`.

## How it works

The skill takes canonical English source files and translates them into each target locale defined in `rules/<locale>.md`, preserving Markdown structure, CLI commands, flags, URLs, and tab/Mermaid syntax, while recording per-file SHA-256 baselines in `.github/localization-state/<locale>.json`.

### Content structure (`ytup` layout)

```text
.
├── README.md                                 # Canonical English root README
├── README.<locale>.md                        # Localized root README (sibling)
├── docs/
│   ├── README.md                             # Canonical English GitHub docs hub
│   ├── {getting-started,guides,reference,architecture}/*.md
│   └── <locale>/
│       ├── README.md                         # Localized GitHub docs hub
│       └── {getting-started,guides,reference,architecture}/*.md
├── skills/
│   ├── README.md                             # Canonical English skills overview
│   ├── README.<locale>.md                    # Localized skills overview (sibling)
│   └── <skill-name>/
│       ├── README.md                         # Canonical English skill README
│       └── README.<locale>.md                # Localized skill README (sibling)
├── website/
│   └── src/
│       ├── data/home/
│       │   ├── root.js                       # Canonical English landing-page copy
│       │   └── <locale>.js                   # Localized landing-page copy
│       └── content/docs/
│           ├── index.mdx                     # Canonical English landing wrapper
│           ├── privacy.mdx                   # Canonical English Privacy Notice
│           └── <locale>/
│               ├── index.mdx                 # Localized landing wrapper
│               └── privacy.mdx               # Localized Privacy Notice
└── .github/
    └── localization-state/
        └── <locale>.json                     # Per-locale SHA-256 source/output baselines
```

### Input contents

The canonical English inputs for localization in `ytup` are:

- `README.md` → `README.<locale>.md`
- `docs/README.md` → `docs/<locale>/README.md`
- `docs/{getting-started,guides,reference,architecture}/*.md` (all English Markdown files directly under `docs/` and its non-locale subdirectories) → `docs/<locale>/<relative-path>`
- `skills/README.md` → `skills/README.<locale>.md`
- `skills/ytup-*/README.md` (each skill's `README.md`) → `skills/ytup-*/README.<locale>.md`
- `website/src/data/home/root.js` → `website/src/data/home/<locale>.js`
- `website/src/content/docs/index.mdx` → `website/src/content/docs/<locale>/index.mdx`
- `website/src/content/docs/privacy.mdx` → `website/src/content/docs/<locale>/privacy.mdx`

Explicitly **out of scope** (never translate):

- Localized outputs (`README.<locale>.md`, `docs/<locale>/**`, `skills/**/README.<locale>.md`, `website/src/content/docs/<locale>/**`) — outputs, never inputs.
- Package registry READMEs (`src/YouTubeUpload.Cli/README.md`, `npm/ytup/README.md`) — English-only for nuget.org and npmjs.com.
- `CONTRIBUTING.md`, `LICENSE`, `skills/*/SKILL.md`, `skills/*/references/*.md`, `skills/*/evals/**`, `samples/**`, `schemas/**`.

### Target locales

Target locales are defined in the `rules` directory as markdown files in this skill (`rules/es-es.md`, `rules/ja-jp.md`, `rules/ko-kr.md`, `rules/pt-br.md`, `rules/zh-cn.md`). **To determine which locales to process, list the files in `rules/`: each `<locale>.md` file corresponds to exactly one supported target locale.** Each locale has its own set of rules and guidelines for translation, ensuring that the localized content is appropriate for the target audience.

Locale identifiers use lowercase with a hyphen (for example, `ko-kr`). This is the canonical casing for the rules filename, `docs/<locale>/`, `README.<locale>.md`, `website/src/content/docs/<locale>/index.mdx`, and `.github/localization-state/<locale>.json`; keep them consistent.

### Output contents

Localized files are written to the `ytup` paths shown in *Content structure* above.

Keep per-file source baselines in `.github/localization-state/<locale>.json` using the format below. This is workflow metadata, not source content to translate. You can inspect drift or sync state deterministically with `node .github/scripts/check-localization-sync.mjs`.

## Localization process

There are three cases for localization. Compare the **canonical English source files** against the existing localized outputs, using each file's recorded baseline in `.github/localization-state/<locale>.json` to detect changes:

- **Original exists, no localized version for the locale:** Create a new localized document.
- **Both original and localized versions exist:** Follow the source-baseline procedure below, then update only the affected sections. Do not re-translate unchanged sections unnecessarily.
- **Localized version exists, but the original has been deleted:** Confirm that the source was deleted, not merely inaccessible or absent from a partial checkout. Delete the corresponding orphaned localized document and then remove its baseline entry; prune only now-empty locale subdirectories. If the mapping is uncertain or the localized file differs from its recorded fingerprint, ask before deleting it.

The process runs in two passes. First, the content is analyzed to identify key phrases and context. Then the `translator` agent performs the initial localization, followed by a review-and-refinement pass by the `evaluator` agent to ensure quality and consistency.

> The `translator` and `evaluator` "agents" are **roles/personas**, not external tools. If no dedicated sub-agents are available, perform them as sequential personas: first adopt the translator role to produce the draft, then adopt the evaluator role to critique and refine that draft against the locale rules. Repeat the refinement loop until the evaluator's criteria pass.

### Source baselines and incremental updates

Maintain a separate entry for each source file in each locale's `.github/localization-state/<locale>.json`. Keys are paths relative to the repository root, preserving the source layout (for example `README.md`, `docs/getting-started/quickstart.md`, `skills/README.md`, `skills/ytup-setup/README.md`, `website/src/content/docs/index.mdx`). The following illustrates the format; replace fingerprint placeholders with actual values:

```json
{
  "version": 1,
  "files": {
    "README.md": {
      "source_commit": null,
      "source_sha256": "<SHA-256 of normalized source text>",
      "localized_sha256": "<SHA-256 of normalized localized text>"
    }
  }
}
```

Fingerprints are lowercase SHA-256 hex digests of UTF-8 text with CRLF and CR line endings normalized to LF. Do not otherwise trim or normalize the text. Use available local hashing tools; no external service is needed.

`source_commit` is either a full Git commit ID containing the exact source text translated at that path, or JSON `null`. It is not the translation's commit or a timestamp. Use `null` for uncommitted source content, untracked files, or non-Git projects when no matching committed source has been established. A fingerprint identifies content but does not provide a retrievable source snapshot.

1. Read the locale's state file and current localized document. A missing file or entry means the baseline is unknown. Malformed metadata or an unsupported version must be reported and resolved with the user, not silently overwritten. Preserve unrelated entries.
2. Capture the current source text and its fingerprint before translating. If the project has Git history and Git is available, resolve the current `HEAD` to a full commit ID and compare the source at that commit with the captured text using the same normalization. Keep that commit as the candidate next baseline only if they match; otherwise use `null`, including for projects without a first commit. Do not update the state file yet. Use repository-relative source paths when running Git commands from the repository root.
3. Compare the current localized fingerprint with `localized_sha256`. If it differs, the output has changed since the last completed localization; use the full reconciliation path below rather than overwriting edits based only on a source diff. If both the source and localized fingerprints match their recorded values, no content update is needed.
4. When the source changed, the localized fingerprint still matches, the recorded `source_commit` is non-null, and the current source is tracked in Git, retrieve the old source using `git --no-pager show "<source_commit>:<source-path>"`. Confirm that its normalized fingerprint matches the recorded `source_sha256` before using it as a baseline. Compare this old source with the captured current source, including committed, staged, and unstaged changes. `git --no-pager diff <source_commit> -- <source-path>` compares the recorded commit with the working tree. A bare `git diff`, `git log`, or the localized file's last commit does not establish this baseline.
5. If the baseline is missing, `null`, inconsistent, or unavailable in local history, or the current file is untracked, disclose that an incremental source diff is unavailable. Reconcile the existing translation against the **entire current source**, preserving accurate sections and valid human edits rather than blindly retranslating. Ask about conflicting edits or ambiguous intent. Do not assume the translation is current or invent a source revision; no commit, fetch, or history rewrite is required.
6. After the localized document passes evaluation, confirm that the source still matches the captured fingerprint and the output has not changed since review. If either changed, reconcile and evaluate the affected content again before recording completion. Save the reviewed output first, then update only that file's state entry with its captured source fingerprint, matching commit or `null`, and saved localized fingerprint. Never advance a baseline for a failed, partial, or paused localization. Report save failures; if state cannot be saved, disclose that the baseline was not updated.

Apply this procedure independently to every file and locale. An existing translation without metadata gains a baseline only after full reconciliation and evaluation, not merely by assigning the current `HEAD`. Do not stage, commit, or publish the localized documents or metadata unless requested.

### Markdown and formatting preservation

Regardless of locale, the following must be preserved exactly and **not** translated:

- YAML frontmatter **keys** (translate values only where appropriate, e.g. `title`, `description`).
- Fenced and inline code: CLI commands (`ytup`, `npm`, `npx -y @ytup/cli`, `dotnet`, `dnx ytup --`), option flags (`--dry-run`, `--json`, `--no-input`), JSON keys, environment variables (`YTUP_*`), OAuth scopes, exit codes, paths, identifiers, and string literals.
- Portable Starlight tab comments (`<!-- tabs:install -->`, `<!-- tab:npm -->`, `<!-- tab:.NET -->`, `<!-- /tabs -->`).
- URLs and external link targets.
- HTML tags, Markdown structure, tables, and admonition markers (when translating callout blockquotes such as `> **Note:**` or `> **Caution:**`, use a recognized localized label supported by `website/src/lib/markdownTransform.js` or GitHub alert syntax `> [!NOTE]` / `> [!CAUTION]`).

Translate human-language prose, **including explanatory human-language comments inside fenced code blocks** (`# ...`, `// ...`; never translate shebangs such as `#!/usr/bin/env bash` or machine directives). Keep heading order and document structure stable.

**Mermaid diagrams (` ```mermaid `):** Preserve Mermaid syntax, node IDs, and technical identifiers (skill names such as `ytup-setup`, CLI flags, file paths, API method names such as `videos.update`, C# namespaces/classes such as `YouTubeUpload.Core`, `IYouTubeClient`), while localizing human-language descriptions and step labels. Always wrap localized node and edge labels in double quotes (`A["..."]`, `H{"..."}`, `-->|"..."|`) so non-ASCII punctuation never breaks the Mermaid parser.

**Heading anchors follow the localized text.** When a heading is translated, its auto-generated anchor/slug changes with it—this is expected. The requirement is that **same-document and cross-document localized anchor links keep resolving**: whenever you translate a heading, update every link targeting it (`](#...)` or `](other-doc.md#...)`) to the localized heading's new slug. Do not leave a link pointing at the original English slug once the heading is translated. Anchors that point into **non-localized** files (such as `CONTRIBUTING.md`) or external URLs keep their original target.

**Relative links and language switchers:**

- Files under `docs/<locale>/<section>/*.md` sit one directory deeper than `docs/<section>/*.md`. Rewrite links to non-localized repository files outside `docs/` accordingly (for example `../../CONTRIBUTING.md` becomes `../../../CONTRIBUTING.md`, `../../samples/video.json` becomes `../../../samples/video.json`, `../../schemas/ytup.schema.json` becomes `../../../schemas/ytup.schema.json`).
- Links between localized files must target the matching locale file: `README.<locale>.md` links to `docs/<locale>/...` and `skills/<name>/README.<locale>.md`; `skills/README.<locale>.md` links to `<name>/README.<locale>.md`, `../docs/<locale>/guides/ai-agent-skills.md`, and `../README.<locale>.md`; `skills/<name>/README.<locale>.md` links to `../../docs/<locale>/guides/ai-agent-skills.md` while keeping `SKILL.md` unchanged.
- Preserve the top language switcher bar (`English | 한국어 | 日本語 | 简体中文 | Español | Português (Brasil)`) on all root, `docs/`, and `skills/` READMEs, with the active locale rendered as plain/bold text and every other locale linked by relative path.
- Image and asset paths point to the original repository assets (for example `assets/icon.svg` in root `README.<locale>.md`) unless a localized asset exists. Every relative link and heading anchor must resolve cleanly (`dotnet test`, `node --test "tests/skills/*.test.mjs"`, and `npm --prefix website run verify`).

### Translator agent

Use the `translator` agent to perform the localization. It should follow the rules and guidelines defined for each target locale document in the `rules` directory.

### Evaluator agent

Use the `evaluator` agent to assess the quality of the localized content. The evaluator checks for accuracy, cultural relevance, and overall quality, following the rules and guidelines defined for the target locale in the `rules` directory.

The evaluator scores the localized document against the locale's **Evaluator Scoring Rubric** (defined in the locale's `rules/<locale>.md`). The rubric uses two tiers: **Tier A** hard-fail criteria that must score 5, and **Tier B** graded criteria (1–5) that must score 4 or 5. A document passes only when **every applicable Tier A criterion scores 5 and every applicable Tier B criterion scores ≥ 4**. If anything falls short, return the document to the translator with specific notes and re-run the translate → evaluate loop until it passes, escalating to a human after the rubric's iteration cap.

## DOs and DON'Ts

- **Do** perform localization only for the target locales defined in the `rules` directory (one `<locale>.md` per supported locale). Do not localize into unsupported locales.
- **Do** preserve Markdown structure, code, tab comments (`<!-- tabs:... -->`), external link/URL targets, and frontmatter keys exactly (see *Markdown and formatting preservation*).
- **Do** translate explanatory human-language comments inside fenced code blocks and descriptive labels inside Mermaid diagrams (wrapping localized Mermaid labels in double quotes while keeping identifiers unchanged).
- **Do** let heading anchors follow the localized heading text, and update same-document and cross-document localized anchor links to match the new slugs so they keep resolving.
- **Do** rewrite relative paths to non-localized repository files from `docs/<locale>/<section>/*.md` (`../../../...`), and link localized documents to their matching locale siblings.
- **Do** keep `.github/localization-state/<locale>.json` synchronized only after evaluation passes, and verify with `node .github/scripts/check-localization-sync.mjs --strict`.
- **Don't** treat localized output files (`README.<locale>.md`, `docs/<locale>/**`, `skills/**/README.<locale>.md`, `website/src/content/docs/<locale>/**`) as source input.
- **Don't** translate `src/YouTubeUpload.Cli/README.md`, `npm/ytup/README.md`, `CONTRIBUTING.md`, `SKILL.md`, or `references/*.md`.
- **Don't** reorder or restructure content; keep headings and their order stable.
- **Don't** translate code, commands, flags, identifiers, or string literals; translate explanatory prose and non-machine-significant code comments only.
