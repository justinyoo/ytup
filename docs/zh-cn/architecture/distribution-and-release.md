# 分发与发布

说明 `ytup` 的供应链控制、NuGet RID 与 npm 原生二进制打包、CI/CD 工作流、无密钥可信发布（Trusted Publishing）以及跨代理技能分发机制。

## 供应链安全

- **集中包管理与锁定文件**：所有 NuGet 包版本统一在 [`Directory.Packages.props`](../../../Directory.Packages.props) 中管理，各项目配备 `packages.lock.json`。CI 使用 `--locked-mode` 执行还原。
- **单一包源**：[`nuget.config`](../../../nuget.config) 通过显式 `packageSourceMapping` 将还原范围限定为仅 `nuget.org`。
- **将 NuGet Audit 视为错误**：`NuGetAudit` 同时扫描直接和传递依赖包（`NuGetAuditMode=all`、`NuGetAuditLevel=low`）；在 `CI=true` 环境下，所有警告——包括 `NU1900`–`NU1904` 漏洞警告——均会导致构建失败。
- **Dependabot（`.github/dependabot.yml`）**：
  - **NuGet**：每周合并提交一个分组拉取请求。由于 Dependabot 不会为引用已更新项目的下游项目重新生成锁定文件（[dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950)），合并前需在 PR 分支运行 `dotnet restore --force-evaluate` 并推送更新后的锁定文件。
  - **.NET SDK**：由于 `global.json` 在特性波次与补丁间自动前滚（`latestFeature`），仅在出现新主版本时提交拉取请求。
  - **GitHub Actions**：每周合并提交一个分组拉取请求；`.github/workflows/` 中的每个 Action 均固定到完整的 40 位提交 SHA，并配置最小权限的 `permissions`。
  - **文档网站（`/website` npm）**：每周合并提交一个分组拉取请求，在 Astro 的 `@astrojs/check` 支持 TypeScript 7 之前忽略 `typescript >=7.0.0`（[withastro/roadmap#1321](https://github.com/withastro/roadmap/discussions/1321)）。
  - **Vally 工具（`/.github/tools/vally`）**：刻意未纳入 Dependabot，因为 GitHub Dependabot 会对修改 `.github/` 下文件的 npm PR 返回 HTTP 400（[dependabot/dependabot-core#15721](https://github.com/dependabot/dependabot-core/issues/15721)）；升级 `@microsoft/vally-cli` 时需手动更新 `.github/tools/vally/package.json` 和 `package-lock.json`。
- **基于标签的版本号**：`MinVer`（位于 `Directory.Build.props`，`MinVerTagPrefix=v`、`MinVerMinimumMajorMinor=0.3`）在编译与打包阶段（而非还原阶段）根据 `v*` Git 标签派生程序集和包版本，确保 `packages.lock.json` 在不同提交和标签之间保持稳定。

## NuGet 特定 RID 的 `.NET tool` 打包

`src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj` 声明了 .NET 10+ 特定 RID 的 `.NET tool` `RuntimeIdentifiers`，运行 `dotnet pack src/YouTubeUpload.Cli -c Release` 会产出 **8** 个 `.nupkg` 产物：

1. 6 个独立、压缩的单文件可执行包：`win-x64`、`win-arm64`、`osx-arm64`、`osx-x64`、`linux-x64`、`linux-arm64`（二进制文件位于 `tools/any/<rid>/` 下）。
2. 1 个依赖框架的 `any` 回退包（启用 `RollForward=Major`），覆盖 Alpine Linux（musl）等其他平台。
3. 1 个顶层 `ytup` 指针包，用于引用上述子包。

由于独立 RID 包位于 `tools/any/<rid>/` 下，使用 .NET 10 SDK（LTS）的用户无需安装 .NET 11 运行时即可安装并运行 `ytup`（包括通过 `dnx` 运行）。

剪裁（Trimming）和 Native AOT 刻意保持禁用，因为 `Google.Apis.YouTube.v3` 依赖 `Newtonsoft.Json` 反射进行序列化，在 `TreatWarningsAsErrors` 开启时会触发 `IL2104`/`IL3053` 警告。

专用包资源：

- NuGet README：[`src/YouTubeUpload.Cli/README.md`](../../../src/YouTubeUpload.Cli/README.md)（`PackageReadmeTests` 强制要求仅使用绝对 `https://` URL 或页内锚点）。
- NuGet 图标：位于 `src/YouTubeUpload.Cli/icon.png` 的 128×128 PNG，由 `assets/icon.svg` 渲染生成（由 `PackageIconTests` 强制校验）。

## npm 原生二进制分发（`@ytup/cli`）

`npm/scripts/pack.mjs` 从已打包的 `.nupkg` 归档中提取完全相同的 6 个独立 RID 可执行文件，重新封装为 **7** 个 npm `.tgz` 归档包：

- 6 个带作用域的平台包：`@ytup/win32-x64`、`@ytup/win32-arm64`、`@ytup/darwin-arm64`、`@ytup/darwin-x64`、`@ytup/linux-x64`、`@ytup/linux-arm64`。
- 1 个主包：`@ytup/cli`（暴露 `ytup` `bin`，要求 `engines.node >= 22`，零运行时依赖项，无 `postinstall` 脚本，并在 `optionalDependencies` 中将全部 6 个平台包精确锁定到当前发布版本）。

设计细节：

- 主包采用带作用域的 `@ytup/cli`，是因为 npm 服务端的拼写仿冒过滤器会将无作用域的 `ytup` 判定为与现有短包名（`yup`、`tsup` 等）过于相似而拦截。
- Linux 平台包声明 `"libc": ["glibc"]`，使 Alpine（musl）主机会自动跳过不兼容二进制文件，并获得指向 `.NET` 工具的清晰回退提示。
- Node.js 启动器（`npm/ytup/bin/ytup.js`）以 `stdio: 'inherit'` 启动平台二进制文件，完整透传退出代码（`0`、`1`、`2`、`3`、`130`），在等待 `ytup` 的 `ConsoleCancellation` 退出流程期间忽略 `SIGINT`，并转发 `SIGTERM`。
- 专用 npm README：[`npm/ytup/README.md`](../../../npm/ytup/README.md)（由 `PackageReadmeTests` 校验）。
- `NpmPackageTests` 强制校验 `npm/ytup/lib/platforms.json`、`npm/ytup/package.json` 和 `YouTubeUpload.Cli.csproj` 之间的 RID 一致性。

## CI 与发布工作流

CI（[`.github/workflows/ci.yml`](../../../.github/workflows/ci.yml)）与发布流程（[`.github/workflows/release.yml`](../../../.github/workflows/release.yml)）共用可复用工作流 [`.github/workflows/_build-and-verify.yml`](../../../.github/workflows/_build-and-verify.yml)：

1. **三操作系统构建与单元测试**（`windows-latest`、`macos-latest`、`ubuntu-latest`）：锁定模式 NuGet 还原、Release 构建、`dotnet test` 以及 `node --test "npm/tests/*.test.mjs"`。当 `verify-tag: true` 时，验证 `GITHUB_REF_NAME` 与 `v<MinVer PackageVersion>` 一致。
2. **打包**（`ubuntu-latest`）：打包全部 8 个 `.nupkg` 文件，并提取打包全部 7 个 npm `.tgz` 归档。
3. **三操作系统 NuGet 冒烟测试**：在使 `DOTNET_ROOT` 失效的环境中安装打包好的 `.nupkg` 产物（包含 Apple Silicon 临时 Mach-O 签名），通过严格 `packageSourceMapping` 确保 `ytup*` 仅从本地产物解析。
4. **三操作系统 npm 冒烟测试**：在使 `DOTNET_ROOT` 失效的 Node.js 22 环境下，从隔离的离线本地回环注册表（`npm/scripts/smoke-registry.mjs`）安装 `@ytup/cli`，验证单平台可选依赖项安装、`--help`、`--version`、`schema` 差异、`validate`、`upload --dry-run`、退出代码 `2` 以及 `--omit=optional` 错误诊断。
5. **构建来源证明（Build provenance attestation）**：在推送至 `main`（公开存储库）及每个发布标签时，通过 `actions/attest-build-provenance` 对所有 `*.nupkg` 和 `*.tgz` 产物签名。

文档网站变更在独立工作流 [`.github/workflows/docs.yml`](../../../.github/workflows/docs.yml) 中运行（包括 `npm ci`、单元测试、`astro check`、`astro build`、`verify-build.mjs`，以及推送至 `main` 时的 GitHub Pages 部署）。`.github/workflows/ci.yml` 忽略 `website/**` 和 `.github/workflows/docs.yml`，但在修改 `docs/**` 时仍会运行 `PackageReadmeTests`。

### 发布流水线（`v*` 标签）

推送版本标签（`vX.Y.Z` 或 `vX.Y.Z-*`）会触发 `.github/workflows/release.yml`：

1. 运行 `_build-and-verify.yml`（`verify-tag: true`）与 `attest`。
2. 在 GitHub `release` 环境中暂停并等待人工审批。
3. 使用无密钥的**可信发布（Trusted Publishing）**（`id-token: write`，无需长期发布密钥）并行运行 **`publish-nuget`** 和 **`publish-npm`**：
   - `publish-nuget` 通过 `NuGet/login` 交换 OIDC 凭据，使用 `--skip-duplicate` 推送 RID 与 `any` 子包，然后严格推送顶层 `ytup` 指针包。
   - `publish-npm` 在 Node.js 24（`npm >= 11.5.1`）上运行 `npm/scripts/publish.mjs`，将预发布版本路由到 `--tag next`，先推送 `@ytup/*` 平台包（跳过重复项）再严格推送 `@ytup/cli`，并自动附带 npm Sigstore 来源证明。
4. 运行 **`github-release`**（`contents: write`），通过 `.github/scripts/release-notes.mjs` 生成结构化发布说明（包含安装命令、按 `.github/release.yml` 分类的 PR、第一父提交日志、来源证明校验命令以及 `.nupkg` SHA-256 校验和）并附上所有 `.nupkg` 文件。
5. 对于正式（非预发布）标签，运行 **`sync-skill-versions`**，调用 `.github/scripts/sync-skill-versions.mjs` 将 `main` 分支上所有插件/插件市场清单与 `skills/*/SKILL.md` 中的 `metadata.version` 字段同步为已发布标签版本。

## AI 代理技能与多代理分发

- 四个独立的代理技能位于 [`skills/`](../../../skills/) 下（`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`）。每个目录都随附 `SKILL.md`、`README.md`、`plugin.json`、`references/`、`evals/<name>/eval.yaml`、`thumbnail.svg`，以及由 `assets/icon.svg` 派生且经过严格校验的 1024×1024 `thumbnail.png`，确保单个技能插件可独立安装并满足 Vally 的 `valid-refs` 策略。
- 跨代理清单统一采用 `ytup` 标识符，覆盖 GitHub Copilot CLI（`marketplace.json`、根目录 `plugin.json`、`skills/*/plugin.json`）、Claude Code（`.claude-plugin/`）、Codex CLI 与 ChatGPT 桌面端（`.agents/plugins/marketplace.json`、`.codex-plugin/plugin.json`）、Cursor（`.cursor-plugin/marketplace.json`）以及 Gemini CLI（`gemini-extension.json`），详见[与 AI 代理配合使用](../guides/ai-agent-skills.md)。
- [`.github/workflows/skill-lint.yml`](../../../.github/workflows/skill-lint.yml) 负责验证清单一致性、严格 PNG 块格式、各技能契约与版本同步（`tests/skills/*.test.mjs`），执行 Vally 静态规范与引用检查（`.github/scripts/lint-skills.mjs`），并使用固定在 `.github/tools/vally/` 中且以 `--ignore-scripts` 安装到 `$RUNNER_TEMP/skills-validation` 的工具对每个 `eval.yaml` 运行 `vally lint --eval-spec <spec> --strict`。
