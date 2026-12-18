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

To test a locally packed tool without pulling from nuget.org, use `--source` (not `--add-source`). Untagged commits produce a `MinVer` prerelease version (such as `0.3.1-alpha.0.1`), so include `--prerelease` or pin `--version`:

```bash
dotnet tool install --global ytup --source ./artifacts/packages --prerelease
# or update an existing global install:
dotnet tool update --global ytup --source ./artifacts/packages --prerelease
```

## Versioning and releases

- Package and assembly versions are derived from `v*` Git tags via `MinVer` (`MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=0.3` in [`Directory.Build.props`](Directory.Build.props)).
- The NuGet package README lives at [`src/YouTubeUpload.Cli/README.md`](src/YouTubeUpload.Cli/README.md) and uses only absolute GitHub URLs (checked by `PackageReadmeTests`), while the root [`README.md`](README.md) uses relative links for GitHub.
- Pushing a version tag such as `v0.3.0` runs [`.github/workflows/release.yml`](.github/workflows/release.yml): locked restore, build, and tests across Windows/macOS/Ubuntu, pack and smoke test, build provenance attestation, manual approval in the `release` GitHub environment, publishing to nuget.org via Trusted Publishing (`NuGet/login`), and creating the GitHub Release with the `.nupkg` attached.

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
