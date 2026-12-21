# Contributing to ytup

See [Architecture overview](docs/architecture/overview.md), [Security design](docs/architecture/security.md), and [Distribution and release](docs/architecture/distribution-and-release.md) for the design decisions, release pipeline, and test suite overview.

## Requirements

- The [.NET 11 SDK](https://dotnet.microsoft.com/download) (pinned in [`global.json`](global.json)).
- [Node.js 22 LTS](https://nodejs.org/) or later to run the npm launcher tests, local npm packaging, and smoke-test scripts (Node.js 22.23.4+ or 24 LTS is required for the Astro documentation site in `website/`, and Node.js 24+ with npm 11.15.0+ for `npm/scripts/bootstrap.mjs`).

## Build, test, and pack

```bash
dotnet build
dotnet test
node --test "npm/tests/*.test.mjs"
node --test "tests/skills/*.test.mjs"
dotnet pack src/YouTubeUpload.Cli -c Release
node npm/scripts/pack.mjs
node npm/scripts/smoke-test.mjs
```

Tests use xUnit v3 on Microsoft.Testing.Platform (configured in `global.json`) plus Node's built-in `node:test` runner for the npm launcher, AI agent skill distribution manifests, per-skill contract tests, and version synchronization. Every test runs offline against fakes—no test signs in or calls YouTube.

To also run static Vally specification, reference, and eval-spec linting against `skills/` locally (the same checks `.github/workflows/skill-lint.yml` runs in CI):

```bash
npm ci --prefix .github/tools/vally --ignore-scripts
node .github/scripts/lint-skills.mjs skills
for spec in skills/*/evals/*/eval.yaml; do
  .github/tools/vally/node_modules/.bin/vally lint --eval-spec "$spec" --strict
done
```

To test a locally packed tool without pulling `ytup` from nuget.org, use `dnx` with `--source` (untagged commits produce a `MinVer` prerelease version such as `0.3.1-alpha.0.1`, so include `--prerelease`):

```bash
dnx ytup --source ./artifacts/packages --prerelease -- --help
```

To test a full `dotnet tool install` of the RID-specific packages locally, map `ytup` and `ytup.*` strictly to `./artifacts/packages` in a temporary `nuget.config` with `packageSourceMapping` (while keeping `nuget.org` for `Microsoft.NETCore.App.Host.*` shim resolution, as `.github/workflows/ci.yml` does), and pass `--configfile` with `--prerelease` or `--version`.

To test the packed npm tarballs locally without publishing to npmjs.com, pack the NuGet packages first, then run `node npm/scripts/pack.mjs` followed by `node npm/scripts/smoke-test.mjs`. The smoke-test script starts an isolated local HTTP registry on `127.0.0.1`, installs `@ytup/cli` globally, verifies that only the host `@ytup/*` package is installed, and runs the `ytup` CLI with `DOTNET_ROOT` invalidated.

## Versioning and releases

- Package and assembly versions are derived from `v*` Git tags via `MinVer` (`MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=0.3` in [`Directory.Build.props`](Directory.Build.props)).
- `dotnet pack src/YouTubeUpload.Cli -c Release` produces eight NuGet packages: six self-contained single-file RID packages (`win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`), the framework-dependent `any` fallback, and the top-level `ytup` pointer package. `node npm/scripts/pack.mjs` extracts those same six binaries into seven npm tarballs (`@ytup/*` platform packages and `@ytup/cli`).
- Dedicated package READMEs live at [`src/YouTubeUpload.Cli/README.md`](src/YouTubeUpload.Cli/README.md) (nuget.org) and [`npm/ytup/README.md`](npm/ytup/README.md) (npmjs.com); both use absolute GitHub URLs or fragments only (checked by `PackageReadmeTests`). The `128x128` PNG NuGet package icon lives at [`src/YouTubeUpload.Cli/icon.png`](src/YouTubeUpload.Cli/icon.png) (rendered from [`assets/icon.svg`](assets/icon.svg), checked by `PackageIconTests`), and `NpmPackageTests` keeps `npm/ytup/lib/platforms.json` and `npm/ytup/package.json` aligned with `YouTubeUpload.Cli.csproj`.
- Pushing a version tag such as `v0.6.0` triggers [`.github/workflows/release.yml`](.github/workflows/release.yml):
  - Runs locked restore, build, and tests (.NET and Node.js 22) across Windows, macOS, and Ubuntu; packs all NuGet and npm packages; runs 3-OS self-contained NuGet and npm smoke tests; attests build provenance; and pauses for manual approval in the `release` GitHub environment.
  - After approval, `publish-nuget` (via `NuGet/login`) and `publish-npm` (via npm OIDC Trusted Publishing) run in parallel—`publish-npm` pushes the `@ytup/*` platform packages before `@ytup/cli` and routes prereleases to `--tag next`—followed by `github-release` with all `.nupkg` files attached.
  - For stable tags (non-prereleases), a `sync-skill-versions` job runs `.github/scripts/sync-skill-versions.mjs` to synchronize all plugin and marketplace manifests and `skills/*/SKILL.md` frontmatter versions to the released tag and pushes the update to `main` (skipped when already in sync), followed by an `update-changelog` job that runs `.github/scripts/update-changelog.mjs` to prepend the release entry to [`CHANGELOG.md`](CHANGELOG.md) on `main`. You can also run `node .github/scripts/sync-skill-versions.mjs --from-tag` or `node .github/scripts/update-changelog.mjs --tag v0.8.0 --dry-run` locally.
  - For one-time initial npm package creation and Trusted Publisher registration, preview the steps with `node npm/scripts/bootstrap.mjs --dry-run`.

## Packages and lock files

Packages are managed centrally in [`Directory.Packages.props`](Directory.Packages.props) with per-project `packages.lock.json` files. CI restores with `--locked-mode` and treats warnings, including NuGet Audit vulnerability warnings, as errors.

After changing a package version, regenerate the lock files and commit them:

```bash
dotnet restore --force-evaluate
```

Dependabot's weekly NuGet pull request needs the same step before CI passes.

## Regenerating the JSON Schema

The JSON Schema is generated from the C# metadata model (`VideoMetadata`). After changing the model, regenerate the committed file (a test and CI fail if it drifts):

```bash
dotnet run --project src/YouTubeUpload.Cli -- schema --output schemas/ytup.schema.json
```

## Documentation website (`website/`)

The Astro + Starlight documentation site lives in `website/` and loads the portable Markdown files in `docs/` directly as its single source of truth via a custom Content Layer loader (`website/src/loaders/ytupDocsLoader.ts`). Keep user documentation edits under `docs/` (and website-specific pages in `website/src/content/docs/index.mdx` and `website/src/content/docs/privacy.mdx`).

```bash
npm ci --prefix website
npm --prefix website run dev
npm --prefix website test
npm --prefix website run check
npm --prefix website run build
npm --prefix website run verify
```

`predev` and `prebuild` automatically copy `schemas/ytup.schema.json` and `assets/icon.svg` into `website/public/` and `website/src/assets/`. Keep `typescript` below `7.0.0` in `website/package.json` (also enforced in [`.github/dependabot.yml`](.github/dependabot.yml)) until Astro's language tooling supports TypeScript 7.

Production analytics (Google Analytics 4 with Consent Mode v2 default-denied and Microsoft Clarity with deferred opt-in loading and Consent API v2) plus the localized consent banner and Cookie Settings controls are injected only on deployment builds via GitHub Actions repository variables (`GA_MEASUREMENT_ID`, `CLARITY_PROJECT_ID`), mapped to `PUBLIC_GA_MEASUREMENT_ID` and `PUBLIC_CLARITY_PROJECT_ID` in [`.github/workflows/docs.yml`](.github/workflows/docs.yml). Local builds and PR previews omit analytics scripts and the consent banner unless those environment variables are explicitly set.

## Multilingual documentation and translation sync

`ytup` ships documentation in English (canonical source of truth) plus five localized locales (`es-es`, `ja-jp`, `ko-kr`, `pt-br`, `zh-cn`):

- Root and skill READMEs sit beside their English counterparts (`README.<locale>.md`, `skills/README.<locale>.md`, `skills/<skill>/README.<locale>.md`).
- Portable documentation lives under `docs/<locale>/` and is served automatically by Starlight alongside `website/src/content/docs/<locale>/index.mdx`, `website/src/content/docs/<locale>/privacy.mdx`, and `website/src/data/home/<locale>.js`.
- Repository-internal localization instructions and per-locale style rubrics live in `.github/skills/localizations/`, and per-file SHA-256 source baselines live in `.github/localization-state/<locale>.json`.

Check translation drift or refresh baselines locally after updating localized files:

```bash
node --test "tests/localization/*.test.mjs"
node .github/scripts/check-localization-sync.mjs
node .github/scripts/check-localization-sync.mjs --strict
```

When English documentation changes on `main`, `.github/workflows/localization-sync.yml` reports stale files and uses GitHub Actions' built-in `GITHUB_TOKEN` (with `copilot-requests: write`, requiring no PAT secret) to open or update a rolling sync PR (`chore/sync-localizations`). While a localized page lags behind its English baseline, `ytupDocsLoader.ts` automatically renders a localized outdated-translation banner linking to the English page.

## Renaming the tool (`AppName`)

The tool's name is defined once, as `AppName` (`ytup`) in [`Directory.Build.props`](Directory.Build.props). It sets the package ID, the command and executable's name, the settings folder `~/.ytup`, the `YTUP_*` environment variables, the schema file name, and the entropy that encrypts tokens. Changing it moves the settings folder and makes existing sign-ins and saved progress unreadable.
