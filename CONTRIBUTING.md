# Contributing to ytup

See [docs/design.md](docs/design.md) for the architecture, design decisions, and test suite overview.

## Requirements

- The [.NET 11 SDK](https://dotnet.microsoft.com/download) (pinned in [`global.json`](global.json)).

## Build, test, and pack

```bash
dotnet build
dotnet test
dotnet pack src/YouTubeUpload.Cli -c Release
```

Tests use xUnit v3 on Microsoft.Testing.Platform (configured in `global.json`). Every test runs offline against fakes—no test signs in or calls YouTube.

To test a locally packed tool without pulling `ytup` from nuget.org, use `dnx` with `--source` (untagged commits produce a `MinVer` prerelease version such as `0.3.1-alpha.0.1`, so include `--prerelease`):

```bash
dnx ytup --source ./artifacts/packages --prerelease -- --help
```

To test a full `dotnet tool install` of the RID-specific packages locally, map `ytup` and `ytup.*` strictly to `./artifacts/packages` in a temporary `nuget.config` with `packageSourceMapping` (while keeping `nuget.org` for `Microsoft.NETCore.App.Host.*` shim resolution, as `.github/workflows/ci.yml` does), and pass `--configfile` with `--prerelease` or `--version`.

## Versioning and releases

- Package and assembly versions are derived from `v*` Git tags via `MinVer` (`MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=0.3` in [`Directory.Build.props`](Directory.Build.props)).
- `dotnet pack src/YouTubeUpload.Cli -c Release` produces eight packages: six self-contained single-file RID packages (`win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`), the framework-dependent `any` fallback, and the top-level `ytup` pointer package.
- The NuGet package README lives at [`src/YouTubeUpload.Cli/README.md`](src/YouTubeUpload.Cli/README.md) (absolute GitHub URLs or fragments only, checked by `PackageReadmeTests`), and the `128x128` PNG package icon lives at [`src/YouTubeUpload.Cli/icon.png`](src/YouTubeUpload.Cli/icon.png) (rendered from [`assets/icon.svg`](assets/icon.svg), checked by `PackageIconTests`).
- Pushing a version tag such as `v0.4.0` triggers [`.github/workflows/release.yml`](.github/workflows/release.yml). The workflow runs locked restore, build, and tests across Windows, macOS, and Ubuntu; packs all eight packages; runs 3-OS self-contained smoke tests; attests build provenance; and pauses for manual approval in the `release` GitHub environment. After approval, it publishes all RID and `any` sub-packages before the top-level pointer package to nuget.org via Trusted Publishing (`NuGet/login`, requiring a nuget.org policy that allows `ytup*` package IDs), then creates the GitHub Release with all `.nupkg` files attached.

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

## Renaming the tool (`AppName`)

The tool's name is defined once, as `AppName` (`ytup`) in [`Directory.Build.props`](Directory.Build.props). It sets the package ID, the command and executable's name, the settings folder `~/.ytup`, the `YTUP_*` environment variables, the schema file name, and the entropy that encrypts tokens. Changing it moves the settings folder and makes existing sign-ins and saved progress unreadable.
