# Distribution and release

Supply-chain controls, NuGet RID and npm native-binary packaging, CI/CD workflows, keyless Trusted Publishing, and cross-agent skill distribution for `ytup`.

## Supply chain

- **Central Package Management and lock files**: all NuGet package versions live in [`Directory.Packages.props`](../../Directory.Packages.props) with per-project `packages.lock.json` files. CI restores with `--locked-mode`.
- **Single package source**: [`nuget.config`](../../nuget.config) restricts restoration to `nuget.org` with explicit `packageSourceMapping`.
- **NuGet Audit as errors**: `NuGetAudit` inspects both direct and transitive packages (`NuGetAuditMode=all`, `NuGetAuditLevel=low`); with `CI=true`, all warnings—including `NU1900`–`NU1904` vulnerability warnings—fail the build.
- **Dependabot (`.github/dependabot.yml`)**:
  - **NuGet**: one grouped weekly pull request. Because Dependabot does not regenerate lock files for projects that reference an updated project ([dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950)), run `dotnet restore --force-evaluate` on the PR branch and push updated lock files before merging.
  - **.NET SDK**: opens pull requests only for new major versions, since `global.json` rolls forward (`latestFeature`) across feature bands and patches.
  - **GitHub Actions**: one grouped weekly pull request; every action in `.github/workflows/` is pinned to a full 40-character commit SHA with least-privilege `permissions`.
  - **Documentation website (`/website` npm)**: one grouped weekly pull request, ignoring `typescript >=7.0.0` until Astro's `@astrojs/check` supports TypeScript 7 ([withastro/roadmap#1321](https://github.com/withastro/roadmap/discussions/1321)).
  - **Vally tooling (`/.github/tools/vally`)**: intentionally omitted from Dependabot because GitHub Dependabot rejects npm pull requests modifying files under `.github/` with HTTP 400 ([dependabot/dependabot-core#15721](https://github.com/dependabot/dependabot-core/issues/15721)); update `.github/tools/vally/package.json` and `package-lock.json` manually when upgrading `@microsoft/vally-cli`.
- **Tag-derived versioning**: `MinVer` (`Directory.Build.props`, `MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=0.3`) derives assembly and package versions from `v*` Git tags at compile/pack time (never restore time), keeping `packages.lock.json` stable across commits and tags.

## NuGet RID-specific `.NET tool` packaging

`src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj` declares .NET 10+ RID-specific `.NET tool` `RuntimeIdentifiers`, producing **eight** `.nupkg` artifacts from `dotnet pack src/YouTubeUpload.Cli -c Release`:

1. Six self-contained, compressed single-file executables: `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64` (binaries placed under `tools/any/<rid>/`).
2. One framework-dependent `any` fallback package (with `RollForward=Major`), covering platforms such as Alpine Linux (musl).
3. One top-level `ytup` pointer package referencing the sub-packages.

Because self-contained RID packages live under `tools/any/<rid>/`, users on the .NET 10 SDK (LTS) can install and run `ytup` (including via `dnx`) without installing the .NET 11 runtime.

Trimming and Native AOT remain intentionally disabled because `Google.Apis.YouTube.v3` serializes with `Newtonsoft.Json` reflection and emits `IL2104`/`IL3053` warnings under `TreatWarningsAsErrors`.

Dedicated package assets:

- NuGet README: [`src/YouTubeUpload.Cli/README.md`](../../src/YouTubeUpload.Cli/README.md) (absolute `https://` URLs or fragments enforced by `PackageReadmeTests`).
- NuGet icon: 128×128 PNG at `src/YouTubeUpload.Cli/icon.png` rendered from `assets/icon.svg` (enforced by `PackageIconTests`).

## npm native-binary distribution (`@ytup/cli`)

`npm/scripts/pack.mjs` extracts the exact same six self-contained RID executables from the packed `.nupkg` archives into **seven** npm `.tgz` tarballs:

- Six scoped platform packages: `@ytup/win32-x64`, `@ytup/win32-arm64`, `@ytup/darwin-arm64`, `@ytup/darwin-x64`, `@ytup/linux-x64`, `@ytup/linux-arm64`.
- One main package: `@ytup/cli` (exposing the `ytup` `bin`, requiring `engines.node >= 22`, zero runtime dependencies, no `postinstall` script, pinning all six platform packages to the exact release version in `optionalDependencies`).

Design details:

- The main package is scoped as `@ytup/cli` because npm's server-side typosquatting filter blocks unscoped `ytup` as too similar to existing short packages (`yup`, `tsup`, etc.).
- Linux platform packages declare `"libc": ["glibc"]` so Alpine (musl) hosts skip incompatible binaries and receive a clear fallback hint pointing to the `.NET` tool.
- The Node.js launcher (`npm/ytup/bin/ytup.js`) spawns the platform binary with `stdio: 'inherit'`, preserves exit codes (`0`, `1`, `2`, `3`, `130`), ignores `SIGINT` while waiting for `ytup`'s `ConsoleCancellation` shutdown, and forwards `SIGTERM`.
- Dedicated npm README: [`npm/ytup/README.md`](../../npm/ytup/README.md) (checked by `PackageReadmeTests`).
- `NpmPackageTests` enforces RID parity across `npm/ytup/lib/platforms.json`, `npm/ytup/package.json`, and `YouTubeUpload.Cli.csproj`.

## CI and release workflows

CI ([`.github/workflows/ci.yml`](../../.github/workflows/ci.yml)) and releases ([`.github/workflows/release.yml`](../../.github/workflows/release.yml)) share the reusable workflow [`.github/workflows/_build-and-verify.yml`](../../.github/workflows/_build-and-verify.yml):

1. **3-OS build and unit tests** (`windows-latest`, `macos-latest`, `ubuntu-latest`): locked NuGet restore, Release build, `dotnet test`, and `node --test "npm/tests/*.test.mjs"`. When `verify-tag: true`, verifies that `GITHUB_REF_NAME` matches `v<MinVer PackageVersion>`.
2. **Pack** (`ubuntu-latest`): packs all 8 `.nupkg` files and extracts/packs all 7 npm `.tgz` tarballs.
3. **3-OS NuGet smoke tests**: installs the packed `.nupkg` artifacts with `DOTNET_ROOT` invalidated (including Apple Silicon ad-hoc Mach-O signing) using a strict `packageSourceMapping` so `ytup*` resolves only from local artifacts.
4. **3-OS npm smoke tests**: installs `@ytup/cli` on Node.js 22 from an isolated offline loopback registry (`npm/scripts/smoke-registry.mjs`) with `DOTNET_ROOT` invalidated, verifying single-platform optional dependency installation, `--help`, `--version`, `schema` diff, `validate`, `upload --dry-run`, exit code `2`, and `--omit=optional` error diagnostics.
5. **Build provenance attestation**: `actions/attest-build-provenance` signs all `*.nupkg` and `*.tgz` artifacts on pushes to `main` (public repo) and on every release tag.

Documentation website changes run in the isolated workflow [`.github/workflows/docs.yml`](../../.github/workflows/docs.yml) (`npm ci`, unit tests, `astro check`, `astro build`, `verify-build.mjs`, and GitHub Pages deployment on pushes to `main`). `.github/workflows/ci.yml` ignores `website/**` and `.github/workflows/docs.yml` while continuing to run `PackageReadmeTests` on `docs/**` edits.

### Release pipeline (`v*` tags)

Pushing a version tag (`vX.Y.Z` or `vX.Y.Z-*`) runs `.github/workflows/release.yml`:

1. Runs `_build-and-verify.yml` (`verify-tag: true`) and `attest`.
2. Pauses for manual approval in the `release` GitHub environment.
3. Runs **`publish-nuget`** and **`publish-npm`** in parallel using keyless **Trusted Publishing** (`id-token: write`, no long-lived publish secrets):
   - `publish-nuget` exchanges OIDC via `NuGet/login`, pushes RID and `any` sub-packages with `--skip-duplicate`, then pushes the strict top-level `ytup` pointer package.
   - `publish-npm` runs `npm/scripts/publish.mjs` on Node.js 24 (`npm >= 11.5.1`), routing prereleases to `--tag next`, pushing `@ytup/*` platform packages (skipping duplicates) before strict `@ytup/cli`, with automatic npm Sigstore provenance.
4. Runs **`github-release`** (`contents: write`), generating structured release notes via `.github/scripts/release-notes.mjs` (install commands, `.github/release.yml`-categorized PRs, first-parent commit log, provenance verification commands, and `.nupkg` SHA-256 checksums) and attaching all `.nupkg` files.
5. For stable (non-prerelease) tags, runs **`sync-skill-versions`**, invoking `.github/scripts/sync-skill-versions.mjs` to align all plugin/marketplace manifests and `skills/*/SKILL.md` `metadata.version` fields with the released tag on `main`.

## AI agent skills and multi-agent distribution

- Four self-contained Agent Skills live under [`skills/`](../../skills/) (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`). Each directory bundles `SKILL.md`, `README.md`, `plugin.json`, `references/`, `evals/<name>/eval.yaml`, `thumbnail.svg`, and a strictly validated 1024×1024 `thumbnail.png` derived from `assets/icon.svg` so standalone per-skill plugin installs work and satisfy Vally's `valid-refs` policy.
- Cross-agent manifests share the `ytup` identifier across GitHub Copilot CLI (`marketplace.json`, root `plugin.json`, `skills/*/plugin.json`), Claude Code (`.claude-plugin/`), Codex CLI and ChatGPT desktop (`.agents/plugins/marketplace.json`, `.codex-plugin/plugin.json`), Cursor (`.cursor-plugin/marketplace.json`), and Gemini CLI (`gemini-extension.json`), documented in [Using with AI agents](../guides/ai-agent-skills.md).
- [`.github/workflows/skill-lint.yml`](../../.github/workflows/skill-lint.yml) validates manifest parity, strict PNG chunks, per-skill contracts, and version sync (`tests/skills/*.test.mjs`), runs static Vally specification and reference linting (`.github/scripts/lint-skills.mjs`), and runs `vally lint --eval-spec <spec> --strict` for every `eval.yaml` using pinned tooling from `.github/tools/vally/` installed into `$RUNNER_TEMP/skills-validation` with `--ignore-scripts`.
