# 아키텍처 개요

`ytup`의 설계 목표, 리포지토리 구성, 업로드 및 수정 파이프라인, 취소 처리, 재개 상태, 기계 판독 자동화 내부 구조, 테스트 범위를 설명합니다.

## 목표 및 범위

`ytup`은 터미널에서 YouTube 동영상을 업로드, 수정, 게시하기 위한 .NET 11 명령줄 도구이며, .NET 전역 도구와 Node.js 네이티브 바이너리 npm 패키지로 이중 배포되고 AI 에이전트 스킬이 함께 제공됩니다.

핵심 설계 목표는 다음과 같습니다.

- 한 번의 명령어로 업로드, 썸네일·자막·재생목록 첨부, 게시 또는 예약 공개까지 완료합니다.
- 앞선 모든 단계가 성공할 때까지 동영상을 **비공개**(private)로 유지합니다.
- 재실행 시 실패하거나 중단된 단계부터 계정·채널 프로필별로 격리된 상태에서 자동 재개합니다.
- 관련 없는 필드를 덮어쓰지 않고 읽기-병합-쓰기 비교(`ytup update`)를 통해 업로드된 동영상을 안전하게 수정합니다.
- API 할당량을 소비하기 전에 YouTube 제한 사항에 맞춰 로컬에서 유효성을 검사합니다.
- 사람 중심 워크플로(대화형 프롬프트, CLI 옵션, JSON 메타데이터)와 기계·에이전트 자동화(`--no-input`, `--yes`, 범위 지정 `--dry-run`, `--json`)를 모두 지원합니다.
- 유사 도구에서 발견된 OAuth, 토큰 저장, 파일 처리 취약점을 방지합니다([보안 설계](security.md) 참고).

지원 범위 외: MCP 서버, 업로드된 동영상의 미디어 파일 교체, 최종 화면, 카드, 다국어 더빙 오디오 트랙, 언어별 썸네일, 언어별 태그([공개 YouTube Data API v3에서 지원하지 않는 기능](../reference/limits-and-quota.md#공개-youtube-data-api-v3에서-지원하지-않는-기능) 참고).

## 리포지토리 아키텍처

```mermaid
flowchart TB
    subgraph Agents["AI 에이전트 스킬 - skills/"]
        Skills["ytup-setup, ytup-prepare, ytup-upload, ytup-update"]
        Manifests["크로스 에이전트 플러그인 및 마켓플레이스 매니페스트"]
    end
    subgraph Npm["npm 배포 - npm/"]
        Launcher["ytup.js Node.js 런처"]
    end
    subgraph Cli["YouTubeUpload.Cli - dotnet tool"]
        Cmd["System.CommandLine 명령어"]
        Ui["Spectre.Console 프롬프트, 표, 진행률"]
        JsonOut["소스 생성 --json DTO"]
    end
    subgraph Core["YouTubeUpload.Core"]
        Meta["Metadata: 모델, JSON 컨텍스트, 스키마, 병합, 유효성 검사"]
        Prof["Profiles: 이름, 구성, 계정·채널 정보, 업로드 기본값"]
        Up["Upload: 플래너, 오케스트레이터, 상태 저장소, IYouTubeClient"]
        Upd["Update: 패치, 검증기, 플래너, 오케스트레이터"]
        Sec["Security: 앱 경로, 보호 파일, InputFileGuard, 마스킹"]
        Auth["Auth: Google OAuth, 토큰 데이터 저장소, 클라이언트 보안 파일"]
        Api["Api: GoogleYouTubeClient"]
    end
    Skills --> Launcher
    Skills --> Cmd
    Launcher --> Cmd
    Cmd --> Ui
    Cmd --> JsonOut
    Cmd --> Meta
    Cmd --> Prof
    Cmd --> Up
    Cmd --> Upd
    Cmd --> Auth
    Upd --> Up
    Upd --> Meta
    Upd --> Sec
    Up --> Sec
    Prof --> Sec
    Auth --> Prof
    Auth --> Sec
    Api --> Up
```

- **`src/YouTubeUpload.Core`**: 메타데이터 모델(`VideoMetadata`, `PlaylistMetadata`), System.Text.Json 소스 생성 컨텍스트 및 JSON Schema 내보내기, 동영상/재생목록 참조 파싱, 병합과 유효성 검사, 프로필 이름/구성/기본값 저장소, 업로드·수정·재생목록(`Playlists/`) 플래너 및 오케스트레이터, `IYouTubeClient`와 `GoogleYouTubeClient`, OAuth, 보안 기본 요소를 포함합니다.
- **`src/YouTubeUpload.Cli`**: System.CommandLine 명령어(`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), Spectre.Console 프롬프트 및 렌더러, 소스 생성 `--json` 출력 모델(`CliJsonModels.cs` / `CliJsonContext.cs`), `.NET tool` 패키징을 담당합니다.
- **`npm/`**: `YouTubeUpload.Cli`가 생성한 여섯 개의 자체 포함 RID 바이너리를 재사용하는 무종속성 Node.js 런처(`@ytup/cli`)와 패키징·스모크 테스트 스크립트를 제공합니다([배포 및 릴리스](distribution-and-release.md) 참고).
- **`skills/`** 및 루트 플러그인 매니페스트: 네 개의 독립형 에이전트 스킬(`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`), 레퍼런스 문서, Vally 역량 평가(Eval), 크로스 에이전트 마켓플레이스·플러그인 매니페스트를 포함합니다.
- **`website/`**: GitHub Pages에 배포되는 Astro + Starlight 정적 문서 웹사이트입니다. 사용자 지정 Content Layer 로더(`website/src/loaders/ytupDocsLoader.ts`)가 `docs/`를 단일 진실 공급원(SSOT)으로 직접 읽어 상대 링크, 콜아웃, 동기화 설치/셸 탭, Mermaid 다이어그램, 표 스크롤 래퍼를 변환하며, `sync-assets.mjs`가 `/schemas/ytup.schema.json`과 `/schemas/ytup-playlist.schema.json`을 게시하고 `starlight-llms-txt`가 `/llms*.txt`를 생성합니다.
- **`tests/YouTubeUpload.Tests`**, **`npm/tests/`**, **`tests/skills/`**, **`website/tests/`**: .NET과 Node.js 전반에 걸친 오프라인 자동화 테스트 스위트입니다.

### 단일 도구 식별자(`AppName`)

도구 이름 `ytup`은 [`Directory.Build.props`](../../../Directory.Build.props)에 `AppName`으로 한 번만 정의되며 어셈블리 메타데이터(`AppInfo`)를 통해 코드에 노출됩니다. 이 값은 다음 항목을 일괄 제어합니다.

- NuGet 패키지 ID, `ToolCommandName`, CLI 어셈블리 이름(`ytup.exe` / `ytup.dll`)
- `--help` 사용법 줄과 실행 가능한 안내 문구(`"Run 'ytup auth login'"`)의 명령어 이름
- 설정 폴더 `~/.ytup`과 환경 변수 접두사(`YTUP_HOME`, `YTUP_CLIENT_SECRET`, `YTUP_PROFILE`)
- 스키마 파일 이름(`ytup.schema.json`, `ytup-playlist.schema.json`), Windows DPAPI 엔트로피, API 클라이언트 애플리케이션 이름

2026년 12월 기준으로 `ytup`은 NuGet, PyPI, crates.io, Homebrew에서 모두 사용 가능했으나, npm에서는 서버 측 유사성 필터가 범위 없는 `ytup`을 차단하므로 npm 패키지는 `@ytup/cli`로 게시하면서도 `ytup` 명령어를 그대로 노출합니다. `AppName`을 변경하면 설정 폴더 위치와 DPAPI 엔트로피가 바뀌어 기존 로그인 정보와 저장된 진행 상태를 읽을 수 없게 됩니다.

### 메타데이터 모델, 스키마 및 샘플 픽스처

- `VideoMetadata`와 `PlaylistMetadata`는 System.Text.Json 소스 생성으로 역직렬화되는 C# 레코드입니다. 각 JSON Schema는 `System.Text.Json.Schema.JsonSchemaExporter`로 같은 레코드에서 생성하고 설명과 YouTube 제한을 주석으로 달아 [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json)과 [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json)에 커밋합니다. 커밋된 파일 중 하나라도 모델과 어긋나면 `SchemaTests`가 실패합니다.
- [`samples/video.json`](../../../samples/video.json)은 완전한 로컬 업로드 드라이 런 픽스처(10초 테스트 동영상, `description.md`, `description-ko.md`, 한국어 현지화, 1280×720 썸네일, 영어·한국어 자막, 만료되는 예약 없음)를 제공하며, [`samples/playlist.json`](../../../samples/playlist.json)은 영어·한국어 설명 파일을 재사용하는 로컬 재생목록 드라이 런 픽스처를 제공합니다. 샘플 동영상은 ffmpeg의 `testsrc2` 패턴과 440 Hz 톤으로 생성했습니다.

  ```bash
  ffmpeg \
    -f lavfi -i testsrc2=size=1280x720:rate=30 \
    -f lavfi -i sine=frequency=440:sample_rate=48000 \
    -t 10 \
    -c:v libx264 -pix_fmt yuv420p \
    -c:a aac -b:a 128k \
    -movflags +faststart \
    video.mp4
  ```

## 업로드 흐름

```mermaid
flowchart LR
    A["유효성 검사"] --> B["요약 + 확인"]
    B --> C["권한 범위 인증"]
    C --> D["비공개로 업로드<br/>재개 가능"]
    D --> E["썸네일"]
    E --> F["자막"]
    F --> G["재생목록"]
    G --> H{"게시"}
    H -->|"public/unlisted"| I["videos.update 공개 상태"]
    H -->|"예약 공개"| J["videos.update private + publishAt"]
    H -->|"private"| K["변경 없음"]
```

1. **유효성 검사**: 병합된 메타데이터를 로컬에서 검사합니다([YouTube API 제한과 할당량](../reference/limits-and-quota.md) 참고).
2. **계획 수립**: 저장된 진행 상태와 비교해 남은 단계, 필요한 OAuth 권한 범위, 예상 할당량을 계산한 뒤 요약을 표시하고 확인을 요청합니다(`--yes`는 확인 생략, `--yes` 없는 비대화형 실행은 업로드 거부).
3. **업로드**: `videos.insert`를 8 MB 청크 단위의 재개 가능한 업로드(Resumable upload, 청크당 제한 시간 10분)로 호출하며 항상 `privacyStatus: private`로 업로드합니다. 기본값은 `part=snippet,status`이며, `localizations`가 비어 있지 않으면 추가 API 호출 없이 `part=snippet,status,localizations`를 전송합니다.
4. **썸네일**: `thumbnails.set`으로 설정합니다.
5. **자막**: 트랙마다 `captions.insert`를 호출합니다.
6. **재생목록**: `playlistItems.insert`로 추가합니다.
7. **게시**: `public`이나 `unlisted`는 `videos.list`로 현재 상태를 가져온 뒤 새 공개 상태로 `videos.update`를 호출합니다. 예약 공개는 타임스탬프가 여전히 미래인지 다시 확인한 뒤 `private`와 `publishAt`을 함께 전송하며, `private`는 아무 요청도 보내지 않습니다.
8. 시청 URL과 YouTube Studio URL을 출력합니다(`--json` 지정 시 JSON 출력).

어느 단계에서든 실패하면 게시 단계 앞에서 실행이 중단되므로 동영상은 비공개 상태를 유지합니다.

### 상태 필드 보존

`videos.update`는 `status` 파트 전체를 교체하며 생략된 가변 필드를 초기화합니다. 따라서 게시 단계에서는 `videos.list`에서 모든 가변 필드(`embeddable`, `license`, `publicStatsViewable`, `selfDeclaredMadeForKids`, `containsSyntheticMedia`)를 복사한 뒤 사용자가 지정한 값만 덮어씁니다. `videos.insert`에서는 사용자가 지정한 필드만 전송하여 미지정 불리언 값이 전송되지 않도록 합니다. `madeForKids`는 읽기 전용이므로 절대 전송하지 않습니다. Google 클라이언트 라이브러리가 `+09` 같은 오프셋을 그대로 직렬화하는 문제를 피하기 위해 `publishAt`은 UTC RFC 3339(`2028-01-15T00:00:00Z`) 형식으로 포맷합니다.

### 재개 상태와 프로필별 격리

진행 상태에는 베어러 자격처럼 동작하는 재개 가능한 업로드 세션 URI가 포함될 수 있으므로, 동영상 파일 옆이 아니라 항상 `~/.ytup` 아래에 매 단계 완료 시 저장됩니다. 상태 파일은 OAuth 토큰과 동일한 수준으로 보호됩니다([토큰 및 상태 저장소](security.md#토큰-및-상태-저장소) 참고).

- `default` 프로필은 프로필 도입 이전 상태가 마이그레이션 없이 재개되도록 `~/.ytup/state/`와 `(정규화 경로, 크기, 마지막 수정 시각)`의 기존 SHA-256 키를 유지합니다.
- 다른 프로필은 정규화된 프로필 이름을 키에 혼합하여 `~/.ytup/profiles/<name>/state/`에 상태를 저장하므로, 같은 동영상 파일을 여러 채널에 독립적으로 업로드할 수 있습니다.
- 동영상 파일을 수정하면 키가 바뀌어 새 업로드가 시작됩니다.
- 중단된 업로드는 저장된 세션 URI에서 이어서 진행하며, 세션이 만료되었다면 새 업로드를 시작합니다. 완료된 단계는 건너뛰고, 썸네일은 파일이 변경되었을 때만 다시 실행하며, 자막 트랙은 `(language, name)`으로 구분하고, 게시는 목표 공개 상태나 예약 시간이 달라졌을 때만 다시 실행합니다.
- `--restart`는 저장된 진행 상태를 무시하되 실제 업로드가 시작되기 직전에만 삭제하므로 `--restart --dry-run`이나 확인 거절 시에는 기존 상태가 보존됩니다.
- `UploadState`는 필드별 해시(`title`, `description`, `tags`, `localizations`)와 적용된 `category`, `language`, 상태 플래그, 자막 파일 지문(`AppliedMetadataState`)을 기록합니다. 이 필드를 수정한 뒤 `ytup upload`를 다시 실행하면 바로 실행할 수 있는 `ytup update` 명령어와 함께 경고를 출력합니다(해시가 기록되지 않은 구버전 상태 파일에서는 오경고를 내지 않습니다).

## 수정 흐름

`ytup update`는 5단계 읽기-병합-쓰기 파이프라인으로 업로드된 동영상을 수정합니다.

1. **대상 해석**: `--video-id`(11자리 순수 ID 또는 지원되는 YouTube URL), `--video <file>`(저장된 `UploadState` 조회), `--meta`의 `video` 필드(`--video-id` 지정 시 무시), 또는 대화형 프롬프트에서 대상 동영상을 결정합니다.
2. **우선순위**: **CLI 옵션 > `--meta` JSON > 현재 YouTube 값**(또는 편집 플래그 미지정 시 **대화형 필드 선택 > 현재 YouTube 값**). 단일 필드 수정이 기존 동영상 메타데이터를 덮어쓰지 않도록 프로필 업로드 기본값(`ytup defaults`)은 의도적으로 제외합니다.
3. **1단계 — 읽기(최소 권한)**: `youtube.readonly`(`youtube.force-ssl`로 충족 가능)로 연결하여 `videos.list(part=snippet,status,localizations)`를 호출합니다. 동영상 채널이 활성 프로필의 캐시된 채널과 다르면 `channelMismatch` 경고를 발생시킵니다. 대화형 실행에서 편집 플래그가 없으면 현재 값을 출력하고 현재 값이 미리 채워진 Spectre의 `MultiSelectionPrompt`(`PromptAsync`)를 엽니다. `captions.list`(`youtube.force-ssl`)와 `playlistItems.list`(`youtube.readonly`)는 최종 패치에 필요할 때만 지연 실행합니다.
4. **병합 및 비교**:
   - **`snippet`**: YouTube가 `defaultAudioLanguage`를 `en-US`로 초기화하지 않도록 `title`, `categoryId`, `description`, `tags`, `defaultLanguage`, `defaultAudioLanguage`를 모두 보존합니다. `--clear-description`/`--clear-tags`(또는 `--meta`의 `""`/`[]`)는 선택 필드를 비웁니다.
   - **`status`**: 가변 필드를 보존하며 강제 비공개 동영상이나 멤버십 전용 동영상에서 `403 forbiddenPrivacySetting` 오류가 발생하지 않도록 항상 현재 `privacyStatus`를 함께 전송합니다. `--publish-at` 없이 `--privacy`를 지정하면 기존 예약 공개를 취소합니다.
   - **`localizations`**: 대소문자를 구분하지 않고 언어별로 병합합니다. 마지막 비기본 다국어 항목을 제거할 때는 YouTube가 빈 `{}` 맵을 무시하므로 기본 언어 항목만 담은 맵을 전송합니다.
   - **최소 파트 전송**: 단일 `videos.update` 호출(50단위)로 변경된 파트만 전송하며, 달라진 내용이 없으면 정상 종료(`isNoOp: true`)합니다.
   - **썸네일, 자막, 재생목록**: 저장된 상태 지문과 일치하는 변경 없는 `--meta` 썸네일·자막은 건너뛰며(CLI 플래그나 `--force-thumbnail`로 재정의 가능), 일치하는 비자동(Non-ASR) 자막 트랙은 `captions.update`(20 MiB 제한 적용)로 교체하거나 새 트랙은 `captions.insert`로 추가합니다. 재생목록 추가는 `playlistItems.list`로 중복을 제거하고 `--remove-playlist`는 일치 항목을 삭제합니다.
5. **요약, `--dry-run`, 확인 및 2단계 — 쓰기**: 변경 전후 비교(Diff), 읽기+쓰기 예상 할당량, 권한 상태를 출력합니다. `--dry-run`은 쓰기 직전에 멈춥니다. 쓰기를 적용하기 전에 읽기 클라이언트 권한을 넘어서는 경우에만 권한 범위를 상향(썸네일 전용은 `youtube.upload`, 메타데이터·자막·재생목록은 `youtube.force-ssl`)하고, 완료 후 일치하는 로컬 `UploadState`를 동기화합니다.

## 프로필, 프롬프트 및 취소 처리

### 프로필 저장소 모델

- 프로필 이름은 대소문자를 구분하지 않고 일치시키며 입력 대소문자를 유지하는 kebab-case(`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`, 최대 64자, OS 예약 장치 이름 거부)를 따릅니다. 저장소 경로, 토큰 키, 업로드 상태 키는 소문자 정규화 키를 사용하고, `profile.json`에 사용자가 입력한 표시 대소문자를 보존합니다(`default`는 항상 소문자).
- 활성 프로필은 `~/.ytup/config.json`에 저장되고, 프로필별 캐시 계정·채널 정보(`accountEmail`, `channelId`, `channelTitle`, `channelHandle`)와 업로드 기본값은 `~/.ytup/profiles/<name>/profile.json`에 저장됩니다. 읽기 작업은 디렉터리나 파일을 절대 생성하지 않아 `--dry-run`과 `auth status`의 무쓰기 보장을 유지합니다.

### 설명 편집기 보안 및 대기 동작

대화형 설명 편집기는 `$VISUAL`, `$EDITOR`, 그리고 Windows에서는 메모장(그 외 OS에서는 `nano`, `vi` 순) 순서로 찾습니다. 임시 파일은 사용자 임시 디렉터리에 생성되며 사용 후 삭제됩니다. 프로젝트 디렉터리에 심어 둔 `cmd.exe`나 `notepad.exe` 같은 로컬 바이너리 하이재킹을 방지하기 위해, 메모장과 `cmd.exe`는 `NoDefaultCurrentDirectoryInExePath`와 함께 시스템 절대 경로로 실행하며 `nano`/`vi`는 `PATH`의 절대 경로 항목에서만 찾습니다. 편집기가 2초 이내에 종료되면(예: `--wait` 없는 VS Code나 탭 메모장) 파일을 읽기 전에 Enter 입력을 기다립니다.

### 취소 처리(`ConsoleCancellation`)

Ctrl+C와 SIGTERM은 공유 `CancellationToken`을 통해 프롬프트, 편집기 대기, 브라우저 로그인 대기, API 호출을 취소하고 터미널 커서를 복원한 뒤 종료 코드 `130`으로 깔끔하게 종료합니다(이미 업로드가 시작된 경우 재개 안내 문구 출력). 500 ms 이내의 두 번째 Ctrl+C는 디바운스되며, 그 이후 한 번 더 누르면 즉시 종료됩니다.

- `ConsoleCancellation`은 `PosixSignalRegistration`을 사용합니다. 명령 실행 중 두 번째 시그널이 들어올 때 처리되지 않은 예외가 발생하는 문제를 피하기 위해 System.CommandLine의 기본 종료 핸들러는 비활성화(`ProcessTerminationTimeout = null`)되어 있습니다.
- 동기 `Prompt`는 스레드를 차단해 취소할 수 없으므로 모든 대화형 프롬프트는 Spectre.Console의 `PromptAsync(prompt, cancellationToken)`을 사용합니다.
- Windows에서는 `code.cmd` 같은 배치 래퍼 편집기에서 Ctrl+C가 `cmd.exe`의 `"Terminate batch job (Y/N)?"` 프롬프트를 유발하지 않도록 설명 편집기를 별도 프로세스 그룹에서 시작합니다.

## 기계 판독 가능한 `--json`과 범위 지정 `--dry-run`

- **범위 지정 `--dry-run`**: 파일, 상태 또는 YouTube 변경을 미리 볼 수 있는 상태 변경 명령어(`upload`, `update`, `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`)에만 연결되며, 읽기 전용 명령어(`auth status`, `auth list`, `defaults show`, `validate`, `schema`)와 `auth login`, `auth switch`에서는 제외됩니다. 비변경 코어 검사 헬퍼(`PrivateFile.PreviewRemoveGroupAndOtherAccess`, `ClientSecretsInstaller.InspectPermissions`, `ClientSecretsInstaller.PreviewInvalidatedSignIns`, `ProfileStore.PreviewDeleteProfile`, `ProtectedTokenDataStore.CountAll`/`CountOrphans`) 덕분에 드라이 런 미리보기와 실제 변경 작업이 `~/.ytup`을 수정하거나 Google을 호출하지 않고도 완전히 동일한 로직을 공유합니다.
- **기계 판독 가능한 `--json`**: `schema`를 제외한 모든 명령어에서 지원합니다. 타입 안전 DTO 레코드(`src/YouTubeUpload.Cli/Json/CliJsonModels.cs`)를 소스 생성 `CliJsonContext`(camelCase, `WhenWritingNull`, 들여쓰기 적용)로 원시 `CliEnvironment.Output`(stdout)에 직접 직렬화하므로 Spectre 표, 프롬프트, 진행률 표시줄이 stdout에 섞이지 않습니다. 파싱 실패와 예외는 정확한 종료 코드(`0`, `1`, `2`, `3`, `130`)를 유지하면서 마스킹된 `CliJsonErrorResponse` 엔벨로프(`command`, `ok: false`, `exitCode`, `error`, 선택적 `hint`/`videoId`/`step`/`issues`)를 출력합니다. 보안 비밀번호와 토큰은 어떤 JSON DTO에도 포함되지 않습니다.

## 테스트

모든 자동화 테스트는 페이크(Fake) 구현을 사용해 완전히 오프라인으로 실행되며, 어떤 테스트도 로그인하거나 YouTube에 연결하지 않습니다.

- **`.NET`(`dotnet test`, `global.json`을 통한 Microsoft.Testing.Platform 기반 xUnit v3)**: JSON 파싱과 상대 경로 해석, 병합 우선순위, 모든 유효성 검사 규칙, 스키마 드리프트(`SchemaTests`), 권한 범위 계획 및 충족 검사, 페이크 `IYouTubeClient` 대상 `UploadOrchestrator`와 `UpdateOrchestrator`의 단계 순서/비교/재개/상태 보존, 보호된 토큰 저장소, 프로필 명명 및 대소문자 보존 해석, 프로필별 토큰/상태/클라이언트 격리, 캐시된 계정·채널 정보, `ytup defaults`, `auth init` 권한 강화 및 선택적 토큰 무효화, `InputFileGuard`(끝점 마침표/공백, 8.3 단축 이름, 정션, 심볼릭 링크, 하드 링크, 프로필 파일), OAuth `state` 검증 및 PKCE 형식, 보안 정보 마스킹, 패키지 README 및 아이콘 검사(`PackageReadmeTests`, `PackageIconTests`, `NpmPackageTests`), 그리고 `auth`, `defaults`, `upload`, `update`, `--json`, 범위 지정 `--dry-run`, 안내 프롬프트, 종료 코드, 취소 처리를 포함한 종단 간 CLI 실행을 검증합니다.
- **npm 런처(`node --test "npm/tests/*.test.mjs"`)**: 플랫폼/libc 판별, 선택적 종속성 누락 진단, 종료 코드 전달, 시그널 처리를 검증합니다.
- **AI 에이전트 스킬(`node --test "tests/skills/*.test.mjs"` + Vally)**: 크로스 에이전트 매니페스트 일치성, 버전 동기화(`sync-skill-versions.mjs`), 엄격한 1024×1024 PNG 청크 검증, 스킬별 워크플로/안전 계약, 상대 링크 해석, 정적 Vally 명세/참조 린트(`.github/scripts/lint-skills.mjs`), 엄격한 Vally 역량 평가 검증(`skills/*/evals/*/eval.yaml`)을 수행합니다.
- **문서 웹사이트(`website/`)**: `npm --prefix website test`는 Markdown 링크/콜아웃/탭/Mermaid/표 변환과 로캘별 폰트 선택을 검증하고, `astro check`는 TypeScript/Astro 타입을 검사하며, `verify-build.mjs`는 생성된 모든 라우트, 섹션 리디렉션, 호스팅 스키마 바이트 일치성, `/llms*.txt` 출력, Light 전용 렌더링, 폰트 격리, 내부 제목 앵커를 검증합니다.

CI는 Windows, macOS, Ubuntu에서 .NET 및 npm 스위트와 3개 OS 패키징 NuGet·npm 스모크 테스트를 실행합니다. 실제 브라우저 로그인과 라이브 YouTube 업로드는 수동 종단 간 검증으로 수행합니다.
