# Installation

Install `ytup` through npm or NuGet, run it on demand without installing, or build and run it directly from source.

## Requirements

Choose one runtime:

- **[Node.js 22 LTS](https://nodejs.org/) or later (npm)**: supported on Windows, macOS, and glibc-based Linux such as Debian or Ubuntu (`x64` and `arm64`), with no .NET runtime required.
- **[.NET 10 SDK](https://dotnet.microsoft.com/download) or later (NuGet)**: platform-specific packages (`x64` and `arm64` on Windows, macOS, and glibc-based Linux) are self-contained, so no separate .NET 11 runtime is required. Other platforms, including Alpine Linux (musl), fall back to the framework-dependent package and require the .NET 11 runtime or later.
- **Building from source**: requires the [.NET 11 SDK](https://dotnet.microsoft.com/download).

## Install with npm (Node.js 22+)

Install [`@ytup/cli`](https://www.npmjs.com/package/@ytup/cli) globally to put `ytup` on your `PATH`:

```bash
npm install --global @ytup/cli
ytup --help
```

- Update: `npm update --global @ytup/cli`
- Uninstall: `npm uninstall --global @ytup/cli`
- npm installs only the self-contained native binary for your OS and CPU through `optionalDependencies` (`@ytup/*`), with zero runtime dependencies and no `postinstall` script.

## Install with .NET (.NET 10 SDK+)

Install [`ytup`](https://www.nuget.org/packages/ytup) as a global .NET tool:

```bash
dotnet tool install --global ytup
ytup --help
```

- Update: `dotnet tool update --global ytup`
- Uninstall: `dotnet tool uninstall --global ytup`
- If your shell cannot find `ytup`, open a new terminal and check that `~/.dotnet/tools` is on your `PATH`.

## Running without installing

### Using `npx` (Node.js 22+)

Run `ytup` directly from npm on Windows, macOS, or glibc-based Linux (`x64`/`arm64`) with no .NET runtime required:

```bash
npx @ytup/cli auth status
npx @ytup/cli --help
```

Always use the scoped package `@ytup/cli` (not unscoped `ytup`). In scripts and AI agent workflows, pass `-y` (`npx -y @ytup/cli ...`) to avoid the interactive install confirmation prompt.

### Using `dnx` (.NET 10 SDK+)

Run `ytup` directly from nuget.org with `dnx` (self-contained packages are selected automatically on Windows, macOS, and Linux `x64`/`arm64`; other platforms use the framework-dependent fallback and need the .NET 11 runtime or later):

```bash
dnx ytup -- auth status
dnx ytup -- --help
```

Put `--` before `ytup` commands and flags so `dnx` does not intercept options such as `--help`, `--version`, or `-v`.

## Running from a local clone

From a clone of the repository (with the .NET 11 SDK installed), pass everything after `--` to `ytup`:

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

Or build once and run the executable directly:

```bash
# macOS and Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows (PowerShell)
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup.exe auth status
```

To test locally packed NuGet or npm packages before publishing, see [Contributing](../../CONTRIBUTING.md#build-test-and-pack).

## Shared settings folder

Every installation and execution method—including npm, the .NET tool, `npx`, `dnx`, and local builds—shares the same `~/.ytup` (`%USERPROFILE%/.ytup` on Windows) settings folder, or the absolute path set in `YTUP_HOME`. Sign-ins, profiles, upload defaults, and saved progress carry over automatically. If both global tools are installed, `PATH` order determines which `ytup` executable runs.
