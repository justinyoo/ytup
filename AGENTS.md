# AGENTS.md

Instructions for AI coding agents working in the `justinyoo/ytup` repository.

## 1. Project Overview & Tool Identity (`AppName`)

`ytup` is a .NET 11 command-line tool for uploading, updating, and publishing YouTube videos from the terminal—via interactive prompts, CLI flags, or schema-validated JSON metadata. It ships as:

- A .NET global tool (`ytup` on nuget.org, 6 self-contained single-file RID sub-packages + `any` fallback + pointer package).
- A zero-dependency Node.js launcher (`@ytup/cli` + 6 `@ytup/*` platform packages on npmjs.com) reusing the exact same native binaries.
- Four companion AI Agent Skills (`skills/`) with cross-agent plugin and marketplace manifests.
- An Astro + Starlight documentation site (`website/`) deployed to GitHub Pages.

**Single tool identity invariant**: `AppName` (`ytup`) is defined once in [`Directory.Build.props`](Directory.Build.props) and surfaced via `AppInfo`. It controls the NuGet package ID, executable/command name, `~/.ytup` settings directory, `YTUP_*` environment variables, schema filename (`ytup.schema.json`), and Windows DPAPI entropy. Never rename `AppName` unless explicitly requested—changing it breaks existing local sign-ins and resume state.

## 2. Repository Layout

| Path | Role |
| --- | --- |
| `src/YouTubeUpload.Core/` | Core library: `VideoMetadata`, STJ source-gen & JSON Schema export, validation, merge, profiles, upload/update planners & orchestrators, `IYouTubeClient` / `GoogleYouTubeClient`, OAuth, security primitives (`InputFileGuard`, `SecretRedactor`, protected stores) |
| `src/YouTubeUpload.Cli/` | `System.CommandLine` commands (`auth`, `defaults`, `upload`, `update`, `validate`, `schema`), `Spectre.Console` UI, source-generated `--json` DTOs (`CliJsonModels.cs` / `CliJsonContext.cs`), `ConsoleCancellation`, NuGet packaging (`README.md`, `icon.png`) |
| `tests/YouTubeUpload.Tests/` | Offline xUnit v3 tests on Microsoft.Testing.Platform (no live Google/YouTube calls) |
| `npm/` | `@ytup/cli` launcher (`npm/ytup/`), packaging/publish/smoke-test scripts (`npm/scripts/`), launcher tests (`npm/tests/`) |
| `skills/` & root manifests | Four Agent Skills (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`), Vally eval specs, and cross-agent manifests (`plugin.json`, `marketplace.json`, `.agents/`, `.claude-plugin/`, `.codex-plugin/`, `.cursor-plugin/`, `gemini-extension.json`) |
| `docs/` | Canonical English Diátaxis documentation (`getting-started/`, `guides/`, `reference/`, `architecture/`) plus 5 localized folders (`es-es/`, `ja-jp/`, `ko-kr/`, `pt-br/`, `zh-cn/`) |
| `website/` | Astro + Starlight docs site reading `docs/` directly via `website/src/loaders/ytupDocsLoader.ts` |
| `schemas/ytup.schema.json` | Committed JSON Schema generated from `VideoMetadata` (drift fails `SchemaTests` and CI) |
| `samples/` | Offline dry-run fixture (`video.json`, `video.mp4`, thumbnail, descriptions, captions) |
| `assets/` | Source brand vector assets (`icon.svg`, `social-preview.svg`, `social-preview.png`) |
| `.github/` | CI/release/docs/lint/i18n workflows, automation scripts, `.github/skills/localizations/`, `.github/localization-state/`, `.github/release.yml`, issue/PR templates |

## 3. Build, Test & Verification Matrix

Run the smallest targeted commands covering every area you modify before finishing:

| Touched area | Required verification commands |
| --- | --- |
| `.NET` (`src/`, `tests/`, `.editorconfig`, build props) | `dotnet build` and `dotnet test` (uses xUnit v3 + Microsoft.Testing.Platform via `global.json`; do **not** run in VSTest mode). For CI parity: `CI=true dotnet build --configuration Release` |
| NuGet package versions (`Directory.Packages.props`) | `dotnet restore --force-evaluate` and commit updated `packages.lock.json` files (CI uses `--locked-mode`) |
| `VideoMetadata` / schema annotations | `dotnet run --project src/YouTubeUpload.Cli -- schema --output schemas/ytup.schema.json` then `dotnet test` |
| npm launcher / packaging (`npm/`, RID changes) | `node --test "npm/tests/*.test.mjs"` (and for full pack verification: `dotnet pack src/YouTubeUpload.Cli -c Release && node npm/scripts/pack.mjs && node npm/scripts/smoke-test.mjs`) |
| AI agent skills / plugin manifests (`skills/`, `*plugin*`, `marketplace.json`) | `node --test "tests/skills/*.test.mjs"`, `npm ci --prefix .github/tools/vally --ignore-scripts`, `node .github/scripts/lint-skills.mjs skills`, and `.github/tools/vally/node_modules/.bin/vally lint --eval-spec <spec> --strict` for each `skills/*/evals/*/eval.yaml` |
| Documentation site (`website/`, `docs/`, `schemas/`, `assets/icon.svg`) | `npm --prefix website test && npm --prefix website run check && npm --prefix website run build && npm --prefix website run verify` |
| Localization (`README*.md`, `docs/`, `skills/*/README*.md`, `website/` home/privacy) | `node --test "tests/localization/*.test.mjs"` and `node .github/scripts/check-localization-sync.mjs --strict` |
| Release / changelog scripts (`.github/scripts/`) | `node --test "tests/scripts/*.test.mjs"` |

## 4. Architecture, C# Coding Conventions (`.editorconfig`), & Core Invariants

### C# Coding Conventions (`.editorconfig`)

Root [`.editorconfig`](.editorconfig) (initialized from `dotnet new editorconfig` and tailored to this repository) is the single source of truth for formatting and Roslyn code-style preferences. Follow it strictly on every edit:

- **Encoding, line endings, indentation**: UTF-8, LF line endings (`*.bat`, `*.cmd`, `*.ps1`, `*.sln` use CRLF; `*.slnx` uses LF), final newline required, trim trailing whitespace (except `*.md`/`*.mdx`). Use **4 spaces** for `*.cs` and **2 spaces** for XML/csproj/slnx/props/JSON/YAML/JS/TS/Astro/Markdown.
- **Namespaces & `using` directives**: File-scoped namespaces (`namespace YouTubeUpload.Core.Metadata;`); place `using` directives outside the namespace with `System.*` sorted first and no blank line separating directive groups.
- **Braces & formatting**: Allman brace style (`csharp_new_line_before_open_brace = all`) and explicit braces for all control-flow blocks (`csharp_prefer_braces = true`).
- **Modern C# style**: Prefer `var` when the type is apparent (`csharp_style_var_when_type_is_apparent = true`), primary constructors, target-typed `new(...)`, collection expressions (`[]`), pattern matching and switch expressions, `readonly` fields, and `static` local/anonymous functions.
- **Naming**:
  - `PascalCase`: types, namespaces, methods, properties, events, constants, `static readonly` fields, enums, and local functions.
  - `IPascalCase`: interfaces. `TPascalCase`: generic type parameters.
  - **`camelCase` without leading `_`**: private instance fields (e.g., `private readonly ProfileStore profileStore`), parameters, and local variables.
- **Zero warnings in CI**: `CI=true` enforces `TreatWarningsAsErrors=true` and turns NuGet Audit vulnerability warnings (`NU1900`–`NU1904`) into errors. Never suppress warnings casually.

### Security & Secret Protection

- **No secrets in output**: Never log, print, or serialize OAuth tokens, authorization codes, or `client_secret.json` values—even under `--verbose` or in `--json` DTOs (`CliJsonModels.cs`). Keep Google's client library logger at `NullLogger`, and route error strings through `SecretRedactor`.
- **Safe input handling**: Open all user-supplied files (video, thumbnail, captions, description files, metadata JSON) through `InputFileGuard` so extension allowlists, magic bytes, and opened-handle exclusions for `~/.ytup` and `client_secret.json` are enforced.
- **Zero-write guarantees**: Read-only commands and `--dry-run` modes must never create `~/.ytup` directories/files or call mutating Google endpoints.
- **Least-privilege OAuth**: Never request broad `youtube` or `youtubepartner` scopes. Respect per-step scope tracking (`youtube.readonly`, `youtube.upload`, `youtube.force-ssl`).

### Cancellation & Interactive Prompts

- Always use Spectre.Console's async `PromptAsync(prompt, cancellationToken)`—**never** synchronous `Prompt`, which blocks Ctrl+C cancellation.
- Keep `System.CommandLine`'s built-in termination handler disabled (`ProcessTerminationTimeout = null`); `ConsoleCancellation` owns Ctrl+C / SIGTERM handling and exit code `130`.

### YouTube Limit & Metadata Model Checklist

Whenever you add or modify a YouTube limit or metadata field, update all coupled locations together:

1. `src/YouTubeUpload.Core/Metadata/MetadataLimits.cs`
2. `src/YouTubeUpload.Core/Metadata/VideoMetadata.cs` (`[Description]` attributes and JSON serialization)
3. CLI option definitions and help text in `src/YouTubeUpload.Cli/Commands/UploadCommand.cs` and/or `UpdateCommand.cs`
4. Regenerate `schemas/ytup.schema.json` via `dotnet run --project src/YouTubeUpload.Cli -- schema --output schemas/ytup.schema.json`
5. Update reference docs (`docs/reference/limits-and-quota.md`, `docs/reference/commands.md`, `docs/reference/metadata-schema.md`) and unit tests

### Dependencies & Packaging Parity

- **Central Package Management (CPM)**: Declare NuGet versions only in [`Directory.Packages.props`](Directory.Packages.props). After any change (including Dependabot NuGet PRs affected by `dependabot-core#13950`), run `dotnet restore --force-evaluate` and commit all `packages.lock.json` files.
- **TypeScript pin in `website/`**: Keep `typescript < 7.0.0` in `website/package.json` until `@astrojs/check` supports TypeScript 7.
- **Package READMEs & icons**: `src/YouTubeUpload.Cli/README.md` (NuGet) and `npm/ytup/README.md` (npm) must use only absolute `https://` URLs or `#` fragments (`PackageReadmeTests`). Keep `src/YouTubeUpload.Cli/icon.png` a valid 128×128 PNG (`PackageIconTests`).
- **RID parity**: Keep the 6 native RID targets synchronized across `src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj`, `npm/ytup/lib/platforms.json`, and `npm/ytup/package.json` (`NpmPackageTests`).

### Testing Invariants

- Every automated test must run completely offline against fakes (`IYouTubeClient`)—never sign in or contact YouTube.
- CI runs on Windows, macOS, and Ubuntu. Tests asserting `InputFileGuard` final paths must compare against `FileIdentity.ResolveRealPath(path)` off Windows (e.g., macOS `/var` symlinks to `/private/var`).

## 5. Documentation & Localization (`i18n`) Workflow

- **Single source of truth**: Author user documentation in portable Markdown under canonical English `docs/` (Diátaxis structure). `website/` loads `docs/` directly through `website/src/loaders/ytupDocsLoader.ts`. Website-only pages live in `website/src/content/docs/index.mdx`, `privacy.mdx`, and `website/src/data/home/root.js`.
- **Multilingual sync**: Five locales (`es-es`, `ja-jp`, `ko-kr`, `pt-br`, `zh-cn`) are tracked with SHA-256 baselines in `.github/localization-state/<locale>.json` and governed by `.github/skills/localizations/SKILL.md` + `rules/<locale>.md`.
- **Avoid unintended drift**: Do not make gratuitous edits to canonical English `README.md`, `docs/**`, or `skills/**/README.md`. When updating localized files, verify with `node .github/scripts/check-localization-sync.mjs --strict`.

## 6. Skills & Multi-Agent Plugin Manifests

- Four Agent Skills live in `skills/` (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`). Keep their workflow/safety contracts aligned with CLI flags (`--no-input`, `--dry-run`, `--json`, `--yes`).
- Keep cross-agent plugin and marketplace manifests in sync (`plugin.json`, `marketplace.json`, `.agents/plugins/`, `.claude-plugin/`, `.codex-plugin/`, `.cursor-plugin/`, `gemini-extension.json`).
- Stable releases automatically synchronize skill and plugin versions via `.github/scripts/sync-skill-versions.mjs`. Always run `node --test "tests/skills/*.test.mjs"` and Vally lint checks after touching any skill or manifest.

## 7. Git, Commits, Pull Request Labeling, & Release Conventions

### Atomic Commits & Pushing

- **Always commit and push**: Unless the user explicitly requests otherwise, always commit and push your changes to the current branch after verifying them.
- Follow **atomic commit conventions**: one cohesive, self-contained logical change per commit.
- Use clear [Conventional Commits](https://www.conventionalcommits.org/) messages (`feat:`, `fix:`, `docs:`, `chore:`, `test:`, `refactor:`).

### Mandatory Pull Request Labeling

**Always apply the appropriate GitHub label(s) when creating a pull request** (e.g., via `gh pr create --label ...` or `gh pr edit --add-label ...` immediately after opening the PR). Both GitHub Release notes (`.github/release.yml` + `.github/scripts/release-notes.mjs`) and automated `CHANGELOG.md` updates categorize changes strictly by PR labels:

| Label | Release Notes / Changelog Category | When to apply |
| --- | --- | --- |
| `enhancement` | New Features (`Added`) | User-facing features, new CLI commands/options, new skills or capabilities |
| `bug` | Bug Fixes (`Fixed`) | Fixes to defects or regressions |
| `documentation` | Documentation | Docs, README, website content, or localization updates |
| `chore` | Maintenance (`Changed`) | Tooling, refactoring, CI/workflows, repository health files |
| `dependencies` | Dependencies | Dependency or SDK bumps |
| `ignore-for-release` | *(Excluded)* | Internal-only PRs that should not appear in release notes or `CHANGELOG.md` |

Apply additional descriptive labels (such as `accessibility` or `.NET`) alongside the primary category label when relevant.

### Versioning & Releases

- Package and assembly versions derive from `v*` Git tags via `MinVer` (`Directory.Build.props`). Workflows needing the version must checkout with `fetch-depth: 0` and read `-target:MinVer -getProperty:PackageVersion`.
- Pushing a `v*` tag runs `.github/workflows/release.yml`: 3-OS build/test/pack/smoke tests, provenance attestations, manual `release` approval, parallel NuGet + npm OIDC publishing, GitHub Release creation, and—for stable tags—post-release sync of skill/plugin versions and `CHANGELOG.md` back to `main`.
