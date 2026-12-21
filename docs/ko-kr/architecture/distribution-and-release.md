# 배포 및 릴리스

`ytup`의 공급망(Supply chain) 보안 통제, NuGet RID 및 npm 네이티브 바이너리 패키징, CI/CD 워크플로, 키 없는 Trusted Publishing, 크로스 에이전트 스킬 배포 구조를 설명합니다.

## 공급망

- **중앙 패키지 관리 및 잠금 파일**: 모든 NuGet 패키지 버전은 [`Directory.Packages.props`](../../../Directory.Packages.props)에서 중앙 관리하며 프로젝트마다 `packages.lock.json`을 둡니다. CI는 `--locked-mode`로 복원합니다.
- **단일 패키지 소스**: [`nuget.config`](../../../nuget.config)는 명시적 `packageSourceMapping`으로 복원 대상을 `nuget.org`로 제한합니다.
- **NuGet Audit 오류 처리**: `NuGetAudit`이 직접·전이 종속성 패키지를 모두 검사하며(`NuGetAuditMode=all`, `NuGetAuditLevel=low`), `CI=true` 환경에서는 `NU1900`–`NU1904` 취약점 경고를 포함한 모든 경고가 빌드를 실패시킵니다.
- **Dependabot(`.github/dependabot.yml`)**:
  - **NuGet**: 주간 단위 단일 그룹 풀 리퀘스트를 생성합니다. Dependabot은 업데이트된 프로젝트를 참조하는 다른 프로젝트의 잠금 파일을 재생성하지 않으므로([dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950)), 병합 전에 PR 브랜치에서 `dotnet restore --force-evaluate`를 실행하고 갱신된 잠금 파일을 푸시해야 합니다.
  - **.NET SDK**: `global.json`이 기능 밴드와 패치 사이에서 롤포워드(`latestFeature`)하므로 새 메이저 버전에 대해서만 풀 리퀘스트를 엽니다.
  - **GitHub Actions**: 주간 단위 단일 그룹 풀 리퀘스트를 생성합니다. `.github/workflows/`의 모든 액션은 최소 권한 `permissions`와 함께 40자리 전체 커밋 SHA로 고정되어 있습니다.
  - **문서 웹사이트(`/website` npm)**: 주간 단위 단일 그룹 풀 리퀘스트를 생성하되, Astro의 `@astrojs/check`가 TypeScript 7을 지원할 때까지 `typescript >=7.0.0`을 제외합니다([withastro/roadmap#1321](https://github.com/withastro/roadmap/discussions/1321)).
  - **Vally 도구(`/.github/tools/vally`)**: GitHub Dependabot이 `.github/` 아래 파일을 수정하는 npm 풀 리퀘스트를 HTTP 400으로 거부하므로([dependabot/dependabot-core#15721](https://github.com/dependabot/dependabot-core/issues/15721)) 의도적으로 Dependabot에서 제외했습니다. `@microsoft/vally-cli`를 업그레이드할 때는 `.github/tools/vally/package.json`과 `package-lock.json`을 수동으로 업데이트하십시오.
- **태그 기반 버전 관리**: `MinVer`(`Directory.Build.props`, `MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=0.3`)가 복원 시점이 아니라 컴파일·패키징 시점에 `v*` Git 태그로부터 어셈블리와 패키지 버전을 도출하므로 커밋과 태그가 바뀌어도 `packages.lock.json`이 안정적으로 유지됩니다.

## NuGet RID별 `.NET tool` 패키징

`src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj`는 .NET 10+ RID별 `.NET tool` `RuntimeIdentifiers`를 선언하며, `dotnet pack src/YouTubeUpload.Cli -c Release` 실행 시 **8개**의 `.nupkg` 아티팩트를 생성합니다.

1. 6개의 자체 포함(Self-contained) 압축 단일 파일 실행 바이너리: `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`(`tools/any/<rid>/` 아래 배치).
2. 1개의 프레임워크 종속(Framework-dependent) `any` 폴백 패키지(`RollForward=Major` 포함, Alpine Linux(musl) 등 지원).
3. 하위 패키지를 참조하는 1개의 최상위 `ytup` 포인터 패키지.

자체 포함 RID 패키지가 `tools/any/<rid>/` 아래에 배치되므로, .NET 10 SDK(LTS) 사용자는 별도의 .NET 11 런타임을 설치하지 않고도(`dnx` 포함) `ytup`을 설치하고 실행할 수 있습니다.

`Google.Apis.YouTube.v3`가 `Newtonsoft.Json` 리플렉션으로 직렬화를 수행해 `TreatWarningsAsErrors` 아래에서 `IL2104`/`IL3053` 경고를 발생시키므로 트리밍(Trimming)과 Native AOT는 의도적으로 비활성화되어 있습니다.

전용 패키지 애셋:

- NuGet README: [`src/YouTubeUpload.Cli/README.md`](../../../src/YouTubeUpload.Cli/README.md)(절대 `https://` URL 또는 프래그먼트만 허용하도록 `PackageReadmeTests`가 강제).
- NuGet 아이콘: `assets/icon.svg`에서 렌더링한 128×128 PNG `src/YouTubeUpload.Cli/icon.png`(`PackageIconTests`가 검증).

## npm 네이티브 바이너리 배포(`@ytup/cli`)

`npm/scripts/pack.mjs`는 패키징된 `.nupkg` 아카이브에서 동일한 6개의 자체 포함 RID 실행 파일을 그대로 추출해 **7개**의 npm `.tgz` 타르볼을 생성합니다.

- 6개의 범위 지정 플랫폼 패키지: `@ytup/win32-x64`, `@ytup/win32-arm64`, `@ytup/darwin-arm64`, `@ytup/darwin-x64`, `@ytup/linux-x64`, `@ytup/linux-arm64`.
- 1개의 메인 패키지: `@ytup/cli`(`ytup` `bin` 노출, `engines.node >= 22` 요구, 런타임 종속성 0개, `postinstall` 스크립트 없음, 6개 플랫폼 패키지를 `optionalDependencies`에 정확한 릴리스 버전으로 고정).

설계 세부 사항:

- npm의 서버 측 타이포스쿼팅(Typosquatting) 필터가 범위 없는 `ytup`을 기존 짧은 패키지(`yup`, `tsup` 등)와 지나치게 유사하다고 차단하므로 메인 패키지 범위를 `@ytup/cli`로 지정했습니다.
- Linux 플랫폼 패키지에는 `"libc": ["glibc"]`를 선언하여 Alpine(musl) 호스트가 호환되지 않는 바이너리를 건너뛰고 `.NET` 도구를 안내하는 명확한 폴백 메시지를 받도록 합니다.
- Node.js 런처(`npm/ytup/bin/ytup.js`)는 플랫폼 바이너리를 `stdio: 'inherit'`로 실행하고 종료 코드(`0`, `1`, `2`, `3`, `130`)를 보존하며, `ytup`의 `ConsoleCancellation` 종료를 기다리는 동안 `SIGINT`를 무시하고 `SIGTERM`을 전달합니다.
- 전용 npm README: [`npm/ytup/README.md`](../../../npm/ytup/README.md)(`PackageReadmeTests`가 검증).
- `NpmPackageTests`가 `npm/ytup/lib/platforms.json`, `npm/ytup/package.json`, `YouTubeUpload.Cli.csproj` 간의 RID 일치성을 강제합니다.

## CI 및 릴리스 워크플로

CI([`.github/workflows/ci.yml`](../../../.github/workflows/ci.yml))와 릴리스([`.github/workflows/release.yml`](../../../.github/workflows/release.yml))는 재사용 가능 워크플로 [`.github/workflows/_build-and-verify.yml`](../../../.github/workflows/_build-and-verify.yml)을 공유합니다.

1. **3개 OS 빌드 및 단위 테스트**(`windows-latest`, `macos-latest`, `ubuntu-latest`): 잠금 모드 NuGet 복원, Release 빌드, `dotnet test`, `node --test "npm/tests/*.test.mjs"`를 실행합니다. `verify-tag: true`일 때는 `GITHUB_REF_NAME`이 `v<MinVer PackageVersion>`과 일치하는지 검증합니다.
2. **패키징**(`ubuntu-latest`): 8개 `.nupkg` 파일을 패키징하고 7개 npm `.tgz` 타르볼을 추출·패키징합니다.
3. **3개 OS NuGet 스모크 테스트**: `DOTNET_ROOT`를 무효화한 상태에서(Apple Silicon 애드혹 Mach-O 서명 포함) 엄격한 `packageSourceMapping`을 사용해 `ytup*`가 로컬 아티팩트에서만 해석되도록 패키징된 `.nupkg` 아티팩트를 설치해 검증합니다.
4. **3개 OS npm 스모크 테스트**: `DOTNET_ROOT`를 무효화한 상태에서 격리된 오프라인 루프백 레지스트리(`npm/scripts/smoke-registry.mjs`)로부터 Node.js 22 환경에 `@ytup/cli`를 설치해 단일 플랫폼 선택적 종속성 설치, `--help`, `--version`, `schema` diff, `validate`, `upload --dry-run`, 종료 코드 `2`, `--omit=optional` 오류 진단을 검증합니다.
5. **빌드 출처 증명(Provenance attestation)**: `actions/attest-build-provenance`가 `main` 푸시(공개 리포지토리) 및 모든 릴리스 태그에서 모든 `*.nupkg`와 `*.tgz` 아티팩트에 서명합니다.

문서 웹사이트 변경 사항은 격리된 워크플로 [`.github/workflows/docs.yml`](../../../.github/workflows/docs.yml)에서 실행됩니다(`npm ci`, 단위 테스트, `astro check`, `astro build`, `verify-build.mjs`, `main` 푸시 시 GitHub Pages 배포). `.github/workflows/ci.yml`은 `website/**`와 `.github/workflows/docs.yml`을 무시하되 `docs/**` 변경 시에는 `PackageReadmeTests`를 계속 실행합니다.

### 릴리스 파이프라인(`v*` 태그)

버전 태그(`vX.Y.Z` 또는 `vX.Y.Z-*`)를 푸시하면 `.github/workflows/release.yml`이 실행됩니다.

1. `_build-and-verify.yml`(`verify-tag: true`)과 `attest`를 실행합니다.
2. `release` GitHub 환경에서 수동 승인을 대기합니다.
3. 장기 보관 게시 비밀 키 없이 키 없는 **Trusted Publishing**(신뢰할 수 있는 게시, `id-token: write`)을 사용하여 **`publish-nuget`** 작업과 **`publish-npm`** 작업을 병렬 실행합니다.
   - `publish-nuget`은 `NuGet/login`으로 OIDC 토큰을 교환해 RID 및 `any` 하위 패키지를 `--skip-duplicate`로 먼저 푸시한 뒤, 최상위 `ytup` 포인터 패키지를 엄격 모드로 푸시합니다.
   - `publish-npm`은 Node.js 24(`npm >= 11.5.1`)에서 `npm/scripts/publish.mjs`를 실행해 프리릴리스는 `--tag next`로 라우팅하고, `@ytup/*` 플랫폼 패키지(중복 건너뜀)를 먼저 푸시한 뒤 엄격 모드로 `@ytup/cli`를 자동 npm Sigstore 출처 증명과 함께 게시합니다.
4. **`github-release`**(`contents: write`) 작업을 실행해 `.github/scripts/release-notes.mjs`로 구조화된 릴리스 노트(설치 명령어, `.github/release.yml` 기준 분류 PR 목록, first-parent 커밋 로그, 출처 증명 검증 명령어, `.nupkg` SHA-256 체크섬)를 생성하고 모든 `.nupkg` 파일을 첨부합니다.
5. 안정(비프리릴리스) 태그의 경우 **`sync-skill-versions`** 작업을 실행하여 `.github/scripts/sync-skill-versions.mjs`로 모든 플러그인·마켓플레이스 매니페스트와 `skills/*/SKILL.md`의 `metadata.version` 필드를 `main`의 릴리스 태그에 맞춥니다.

## AI 에이전트 스킬 및 멀티 에이전트 배포

- 네 개의 독립형 에이전트 스킬(`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`)이 [`skills/`](../../../skills/) 아래에 위치합니다. 각 디렉터리에는 독립형 개별 스킬 플러그인 설치가 정상 동작하고 Vally의 `valid-refs` 정책을 충족하도록 `SKILL.md`, `README.md`, `plugin.json`, `references/`, `evals/<name>/eval.yaml`, `thumbnail.svg`, 그리고 `assets/icon.svg`에서 생성해 엄격히 검증한 1024×1024 `thumbnail.png`가 번들되어 있습니다.
- 크로스 에이전트 매니페스트는 GitHub Copilot CLI(`marketplace.json`, 루트 `plugin.json`, `skills/*/plugin.json`), Claude Code(`.claude-plugin/`), Codex CLI 및 ChatGPT desktop(`.agents/plugins/marketplace.json`, `.codex-plugin/plugin.json`), Cursor(`.cursor-plugin/marketplace.json`), Gemini CLI(`gemini-extension.json`) 전반에서 동일한 `ytup` 식별자를 공유합니다([AI 에이전트와 함께 쓰기](../guides/ai-agent-skills.md) 참고).
- [`.github/workflows/skill-lint.yml`](../../../.github/workflows/skill-lint.yml)은 매니페스트 일치성, 엄격한 PNG 청크, 스킬별 계약, 버전 동기화(`tests/skills/*.test.mjs`)를 검증하고, 정적 Vally 명세·참조 린트(`.github/scripts/lint-skills.mjs`)를 실행하며, `.github/tools/vally/`에 고정된 도구를 `--ignore-scripts`로 `$RUNNER_TEMP/skills-validation`에 설치해 모든 `eval.yaml`에 대해 `vally lint --eval-spec <spec> --strict`를 실행합니다.
