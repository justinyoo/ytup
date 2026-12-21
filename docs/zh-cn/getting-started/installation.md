# 安装指南

通过 npm 或 NuGet 安装 `ytup`，无需安装按需直接运行，或直接从源码构建运行。

## 环境要求

任选以下一种运行时：

- **[Node.js 22 LTS](https://nodejs.org/) 或更高版本（npm）**：支持 Windows、macOS 和基于 glibc 的 Linux（如 Debian 或 Ubuntu，`x64` 与 `arm64`），无需 .NET 运行时。
- **[.NET 10 SDK](https://dotnet.microsoft.com/download) 或更高版本（NuGet）**：平台专用包（Windows、macOS 和基于 glibc 的 Linux 上的 `x64` 与 `arm64`）均为独立包，无需单独安装 .NET 11 运行时。其他平台（包括 Alpine Linux 的 musl）会回退到依赖框架的包，需要 .NET 11 或更高版本运行时。
- **从源码构建**：需要 [.NET 11 SDK](https://dotnet.microsoft.com/download)。

## 使用 npm 安装（Node.js 22+）

全局安装 [`@ytup/cli`](https://www.npmjs.com/package/@ytup/cli)，将 `ytup` 加入 `PATH`：

```bash
npm install --global @ytup/cli
ytup --help
```

- 更新：`npm update --global @ytup/cli`
- 卸载：`npm uninstall --global @ytup/cli`
- npm 通过 `optionalDependencies`（`@ytup/*`）仅安装适用于当前操作系统和 CPU 的独立原生二进制文件，零运行时依赖项，且无 `postinstall` 脚本。

## 使用 .NET 安装（.NET 10 SDK+）

将 [`ytup`](https://www.nuget.org/packages/ytup) 安装为 .NET 全局工具：

```bash
dotnet tool install --global ytup
ytup --help
```

- 更新：`dotnet tool update --global ytup`
- 卸载：`dotnet tool uninstall --global ytup`
- 如果 Shell 找不到 `ytup`，打开新终端并检查 `~/.dotnet/tools` 是否在 `PATH` 中。

## 无需安装直接运行

### 使用 `npx`（Node.js 22+）

在 Windows、macOS 或基于 glibc 的 Linux（`x64`/`arm64`）上直接从 npm 运行 `ytup`，无需 .NET 运行时：

```bash
npx -y @ytup/cli auth status
npx -y @ytup/cli --help
```

务必使用带作用域的包名 `@ytup/cli`（不要使用无作用域的 `ytup`）；`-y` 用于跳过 npm 的交互式安装确认提示。

### 使用 `dnx`（.NET 10 SDK+）

使用 `dnx` 直接从 nuget.org 运行 `ytup`（Windows、macOS 和 Linux `x64`/`arm64` 会自动选择独立包；其他平台使用依赖框架的回退包，需要 .NET 11 或更高版本运行时）：

```bash
dnx ytup -- auth status
dnx ytup -- --help
```

在 `ytup` 命令与选项前保留 `--`，避免 `dnx` 拦截 `--help`、`--version` 或 `-v` 等参数。

## 从本地克隆运行

在已安装 .NET 11 SDK 的存储库克隆目录中，将 `--` 之后的所有参数传给 `ytup`：

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

或者构建一次后直接运行可执行文件：

```bash
# macOS 和 Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows（PowerShell）
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup.exe auth status
```

如需在发布前测试本地打包的 NuGet 或 npm 包，参见[参与贡献](../../../CONTRIBUTING.md#build-test-and-pack)。

## 共享配置文件夹

所有安装和运行方式——包括 npm、.NET 工具、`npx`、`dnx` 和本地构建——都共用同一个 `~/.ytup`（Windows 为 `%USERPROFILE%/.ytup`）配置文件夹，或由 `YTUP_HOME` 指定的绝对路径。登录状态、配置文件、上传默认值和已保存的进度都会自动沿用。如果同时安装了两个全局工具，实际执行的 `ytup` 由 `PATH` 顺序决定。
