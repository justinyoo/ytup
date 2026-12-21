# 配布とリリース

`ytup` のサプライチェーン管理、NuGet RID および npm ネイティブバイナリのパッケージング、CI/CD ワークフロー、キーレスの Trusted Publishing、クロスエージェント向けスキル配布について解説します。

## サプライチェーン

- **Central Package Management とロックファイル**: すべての NuGet パッケージバージョンは [`Directory.Packages.props`](../../../Directory.Packages.props) で一元管理し、プロジェクトごとに `packages.lock.json` を保持しています。CI では `--locked-mode` で復元します。
- **単一のパッケージソース**: [`nuget.config`](../../../nuget.config) で明示的な `packageSourceMapping` を設定し、復元元を `nuget.org` のみに制限しています。
- **NuGet Audit のエラー扱い**: `NuGetAudit` が直接依存と推移的依存の両方を検査します (`NuGetAuditMode=all`、`NuGetAuditLevel=low`)。`CI=true` の環境では、`NU1900`–`NU1904` の脆弱性警告を含むすべての警告でビルドを失敗させます。
- **Dependabot (`.github/dependabot.yml`)**:
  - **NuGet**: 週次で 1 つのグループ化 PR を作成します。Dependabot は更新されたプロジェクトを参照する他プロジェクトのロックファイルを再生成しないため ([dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950))、マージ前に PR ブランチで `dotnet restore --force-evaluate` を実行して更新済みロックファイルをプッシュします。
  - **.NET SDK**: `global.json` が機能バンドやパッチ間でロールフォワード (`latestFeature`) するため、新しいメジャーバージョンのみ PR を作成します。
  - **GitHub Actions**: 週次で 1 つのグループ化 PR を作成します。`.github/workflows/` 内のすべてのアクションは 40 文字のフルコミット SHA にピン留めし、最小権限の `permissions` を設定しています。
  - **ドキュメントサイト (`/website` npm)**: Astro の `@astrojs/check` が TypeScript 7 に対応するまで ([withastro/roadmap#1321](https://github.com/withastro/roadmap/discussions/1321)) `typescript >=7.0.0` を除外し、週次で 1 つのグループ化 PR を作成します。
  - **Vally ツール (`/.github/tools/vally`)**: GitHub Dependabot が `.github/` 配下のファイルを変更する npm PR を HTTP 400 で拒否するため ([dependabot/dependabot-core#15721](https://github.com/dependabot/dependabot-core/issues/15721))、意図的に Dependabot 対象外としています。`@microsoft/vally-cli` を更新する際は `.github/tools/vally/package.json` と `package-lock.json` を手動で更新します。
- **タグ由来のバージョニング**: `MinVer` (`Directory.Build.props`、`MinVerTagPrefix=v`、`MinVerMinimumMajorMinor=0.3`) が復元時ではなくコンパイル/パック時に `v*` Git タグからアセンブリとパッケージのバージョンを導出するため、コミットやタグをまたいでも `packages.lock.json` が安定して保たれます。

## NuGet RID 別 `.NET tool` パッケージング

`src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj` では .NET 10 以降の RID 別 `.NET tool` 用 `RuntimeIdentifiers` を宣言しており、`dotnet pack src/YouTubeUpload.Cli -c Release` から **8 個**の `.nupkg` 成果物を生成します。

1. 6 種の自己完結型・圧縮単一ファイル実行バイナリ: `win-x64`、`win-arm64`、`osx-arm64`、`osx-x64`、`linux-x64`、`linux-arm64` (バイナリは `tools/any/<rid>/` に配置)。
2. 1 種のフレームワーク依存 `any` フォールバックパッケージ (`RollForward=Major` 付き)。Alpine Linux (musl) などのプラットフォーム向け。
3. サブパッケージを参照するトップレベルの `ytup` ポインターパッケージ 1 種。

自己完結型 RID パッケージが `tools/any/<rid>/` 配下に配置されるため、.NET 10 SDK (LTS) を利用するユーザーは .NET 11 ランタイムをインストールせずに `ytup` をインストール・実行 (`dnx` 経由を含む) できます。

`Google.Apis.YouTube.v3` が `Newtonsoft.Json` のリフレクションによるシリアライズを使用しており `TreatWarningsAsErrors` 下で `IL2104`/`IL3053` 警告を発生させるため、トリミングと Native AOT は意図的に無効化しています。

パッケージ専用アセット:

- NuGet README: [`src/YouTubeUpload.Cli/README.md`](../../../src/YouTubeUpload.Cli/README.md) (`PackageReadmeTests` により絶対 `https://` URL またはフラグメントのみを強制)。
- NuGet アイコン: `assets/icon.svg` からレンダリングした 128×128 PNG (`src/YouTubeUpload.Cli/icon.png`、`PackageIconTests` で検証)。

## npm ネイティブバイナリ配布 (`@ytup/cli`)

`npm/scripts/pack.mjs` は、パック済みの `.nupkg` アーカイブから同一の 6 種の自己完結型 RID 実行ファイルを抽出し、**7 個**の npm `.tgz` tarball を生成します。

- 6 種のスコープ付きプラットフォームパッケージ: `@ytup/win32-x64`、`@ytup/win32-arm64`、`@ytup/darwin-arm64`、`@ytup/darwin-x64`、`@ytup/linux-x64`、`@ytup/linux-arm64`。
- 1 種のメインパッケージ: `@ytup/cli` (`ytup` の `bin` を公開、`engines.node >= 22`、ランタイム依存関係ゼロ、`postinstall` スクリプトなし、全 6 種のプラットフォームパッケージを `optionalDependencies` に厳密なリリースバージョンでピン留め)。

設計上のポイント:

- npm のサーバー側タイポスクワッティングフィルターが短い既存パッケージ (`yup`、`tsup` など) との類似を理由にスコープなしの `ytup` をブロックするため、メインパッケージは `@ytup/cli` としてスコープ付きで公開しています。
- Linux プラットフォームパッケージには `"libc": ["glibc"]` を宣言しており、Alpine (musl) 環境では非互換バイナリをスキップして `.NET` ツールへのフォールバック案内を明確に表示します。
- Node.js ランチャー (`npm/ytup/bin/ytup.js`) は `stdio: 'inherit'` でプラットフォームバイナリを起動し、終了コード (`0`、`1`、`2`、`3`、`130`) をそのまま維持し、`ytup` の `ConsoleCancellation` シャットダウン待機中は `SIGINT` を無視しつつ `SIGTERM` を転送します。
- 専用 npm README: [`npm/ytup/README.md`](../../../npm/ytup/README.md) (`PackageReadmeTests` で検査)。
- `NpmPackageTests` が `npm/ytup/lib/platforms.json`、`npm/ytup/package.json`、`YouTubeUpload.Cli.csproj` 間での RID 整合性を強制しています。

## CI とリリースワークフロー

CI ([`.github/workflows/ci.yml`](../../../.github/workflows/ci.yml)) とリリース ([`.github/workflows/release.yml`](../../../.github/workflows/release.yml)) は、再利用可能ワークフロー [`.github/workflows/_build-and-verify.yml`](../../../.github/workflows/_build-and-verify.yml) を共有しています。

1. **3 OS でのビルドと単体テスト** (`windows-latest`、`macos-latest`、`ubuntu-latest`): ロックモードの NuGet 復元、Release ビルド、`dotnet test`、`node --test "npm/tests/*.test.mjs"` を実行。`verify-tag: true` の場合は `GITHUB_REF_NAME` が `v<MinVer PackageVersion>` と一致することも検証します。
2. **パッケージング** (`ubuntu-latest`): 全 8 個の `.nupkg` ファイルをパックし、全 7 個の npm `.tgz` tarball を抽出・パックします。
3. **3 OS NuGet スモークテスト**: `DOTNET_ROOT` を無効化した状態でパック済み `.nupkg` 成果物をインストールし (Apple Silicon でのアドホック Mach-O 署名を含む)、厳格な `packageSourceMapping` により `ytup*` がローカル成果物からのみ解決されることを検証します。
4. **3 OS npm スモークテスト**: `DOTNET_ROOT` を無効化した状態で、隔離されたオフライン・ループバックレジストリ (`npm/scripts/smoke-registry.mjs`) から Node.js 22 上に `@ytup/cli` をインストールし、単一プラットフォームの任意依存インストール、`--help`、`--version`、`schema` 差分、`validate`、`upload --dry-run`、終了コード `2`、`--omit=optional` 時のエラー診断を検証します。
5. **ビルド来歴証明 (Build provenance attestation)**: `main` へのプッシュ (公開リポジトリ) およびすべてのリリースタグにおいて、`actions/attest-build-provenance` が全 `*.nupkg` と `*.tgz` 成果物に署名します。

ドキュメントサイトの変更は独立したワークフロー [`.github/workflows/docs.yml`](../../../.github/workflows/docs.yml) で実行されます (`npm ci`、単体テスト、`astro check`、`astro build`、`verify-build.mjs`、`main` プッシュ時の GitHub Pages デプロイ)。`.github/workflows/ci.yml` は `website/**` と `.github/workflows/docs.yml` を無視しつつ、`docs/**` 編集時には引き続き `PackageReadmeTests` を実行します。

### リリースパイプライン (`v*` タグ)

バージョンタグ (`vX.Y.Z` または `vX.Y.Z-*`) をプッシュすると `.github/workflows/release.yml` が実行されます。

1. `_build-and-verify.yml` (`verify-tag: true`) と `attest` を実行します。
2. GitHub の `release` 環境で手動承認のため一時停止します。
3. キーレスの **Trusted Publishing** (`id-token: write`、長期的な公開シークレット不要) を使って **`publish-nuget`** と **`publish-npm`** を並列実行します。
   - `publish-nuget` は `NuGet/login` 経由で OIDC を交換し、RID および `any` サブパッケージを `--skip-duplicate` でプッシュしてから、厳格なトップレベル `ytup` ポインターパッケージをプッシュします。
   - `publish-npm` は Node.js 24 (`npm >= 11.5.1`) 上で `npm/scripts/publish.mjs` を実行し、プレリリースは `--tag next` に振り分け、重複をスキップしながら `@ytup/*` プラットフォームパッケージを先にプッシュしたうえで厳格な `@ytup/cli` を自動 npm Sigstore 来歴証明付きで公開します。
4. **`github-release`** (`contents: write`) を実行し、`.github/scripts/release-notes.mjs` で構造化リリースノート (インストールコマンド、`.github/release.yml` で分類された PR、first-parent コミットログ、来歴証明の検証コマンド、`.nupkg` の SHA-256 チェックサム) を生成して全 `.nupkg` ファイルを添付します。
5. 安定版 (非プレリリース) タグの場合は **`sync-skill-versions`** を実行し、`.github/scripts/sync-skill-versions.mjs` により `main` 上の全プラグイン/マーケットプレイスマニフェストおよび `skills/*/SKILL.md` の `metadata.version` をリリースタグと同期します。

## AI エージェントスキルとマルチエージェント配布

- 4 つの自己完結型 Agent Skills が [`skills/`](../../../skills/) 配下にあります (`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`)。個別のスキルプラグインとして単独インストールしても動作し、かつ Vally の `valid-refs` ポリシーを満たすよう、各ディレクトリには `SKILL.md`、`README.md`、`plugin.json`、`references/`、`evals/<name>/eval.yaml`、`thumbnail.svg`、および `assets/icon.svg` から生成して厳格に検証された 1024×1024 の `thumbnail.png` を同梱しています。
- クロスエージェントマニフェストは GitHub Copilot CLI (`marketplace.json`、ルートの `plugin.json`、`skills/*/plugin.json`)、Claude Code (`.claude-plugin/`)、Codex CLI および ChatGPT デスクトップ (`.agents/plugins/marketplace.json`、`.codex-plugin/plugin.json`)、Cursor (`.cursor-plugin/marketplace.json`)、Gemini CLI (`gemini-extension.json`) で共通の `ytup` 識別子を共有しており、[AI エージェントでの利用](../guides/ai-agent-skills.md)に記載しています。
- [`.github/workflows/skill-lint.yml`](../../../.github/workflows/skill-lint.yml) では、マニフェスト整合性、厳格な PNG チャンク、スキルごとの契約、バージョン同期 (`tests/skills/*.test.mjs`) を検証し、静的な Vally 仕様・リファレンスリント (`.github/scripts/lint-skills.mjs`) を実行したうえで、`.github/tools/vally/` にピン留めされたツールを `--ignore-scripts` で `$RUNNER_TEMP/skills-validation` にインストールし、すべての `eval.yaml` に対して `vally lint --eval-spec <spec> --strict` を実行します。
