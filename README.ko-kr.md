# <img src="assets/icon.svg" alt="" width="32" height="32" align="absmiddle" /> ytup

[English](README.md) | 한국어 | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

[![npm 버전](https://img.shields.io/npm/v/%40ytup%2Fcli?logo=npm&label=npm)](https://www.npmjs.com/package/@ytup/cli)
[![npm 다운로드 수](https://img.shields.io/npm/d18m/%40ytup%2Fcli?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/@ytup/cli)
[![NuGet 버전](https://img.shields.io/nuget/v/ytup?logo=nuget&label=NuGet)](https://www.nuget.org/packages/ytup)
[![NuGet 다운로드 수](https://img.shields.io/nuget/dt/ytup?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/ytup)
[![GitHub 스타](https://img.shields.io/github/stars/justinyoo/ytup?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/ytup)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

`ytup`은 YouTube Studio를 클릭하며 오가지 않고도 터미널에서 YouTube 동영상을 업로드, 수정, 게시할 수 있는 .NET 11 명령줄 도구(CLI)입니다. 다음 세 가지 방식으로 사용할 수 있습니다.

- **대화형**: `ytup upload` 또는 `ytup update`를 실행하고 안내 프롬프트에 응답합니다. 동영상 설명은 기본 편집기에서 열립니다.
- **옵션**: 제목, 태그, 다국어 현지화, 썸네일, 자막, 재생목록, 공개 상태 또는 예약 공개 시간을 명령줄에서 직접 전달합니다.
- **JSON 메타데이터**: VS Code에서 스키마 기반 자동 완성과 유효성 검사를 지원하는 JSON 파일로 메타데이터를 관리합니다.

모든 업로드는 먼저 YouTube 제한 사항에 맞춰 로컬에서 유효성을 검사한 뒤 **비공개**(private)로 업로드합니다. 이어서 썸네일, 자막, 재생목록을 적용하고, 마지막 단계에서만 공개(public) 또는 일부 공개(unlisted)로 전환하거나 예약 공개를 설정합니다. 중간에 오류가 발생하더라도 동영상은 비공개 상태를 유지하며, 같은 명령어를 다시 실행하면 중단된 업로드를 포함해 멈춘 단계부터 자동으로 재개합니다. 이미 업로드된 동영상은 `ytup update`로 수정할 수 있으며, 이름이 지정된 **프로필**(Profile)(`auth login --profile`, `auth switch --profile`, `auth list`)과 프로필별 업로드 기본값(`ytup defaults`)을 통해 여러 Google 계정과 YouTube 채널을 손쉽게 관리할 수 있습니다.

## 문서 빠른 링크

- [문서 웹사이트](https://justinyoo.github.io/ytup/ko-kr/) — 검색 가능한 Astro Starlight 사이트(동기화된 설치 탭, [호스팅 JSON Schema](https://justinyoo.github.io/ytup/schemas/ytup.schema.json), [`/llms.txt`](https://justinyoo.github.io/ytup/llms.txt) 제공)
- [문서 허브](docs/ko-kr/README.md) — GitHub의 전체 Diátaxis 문서 목차(시작하기, 가이드, 레퍼런스, 아키텍처)
- [Google Cloud 설정](docs/ko-kr/getting-started/google-cloud-setup.md) — OAuth 클라이언트 생성 및 설치, 로그인 문제 해결, 액세스 취소
- [명령어 및 옵션](docs/ko-kr/reference/commands.md) — 명령어별 옵션 표(`auth`, `defaults`, `upload`, `update`, `validate`, `schema`), 공통 옵션, 환경 변수, 종료 코드
- [스크립트와 자동화](docs/ko-kr/guides/automation.md) — `--no-input`, `--yes`, 범위 지정 `--dry-run`, 기계 판독 가능한 `--json` 사용 예
- [AI 에이전트와 함께 쓰기](docs/ko-kr/guides/ai-agent-skills.md) — GitHub Copilot CLI, Claude Code, Codex, Cursor, Gemini CLI에서 `ytup` AI 에이전트 스킬 설치 및 사용
- [아키텍처 및 보안](docs/ko-kr/architecture/overview.md) — 리포지토리 구조, 업로드/수정 흐름, [보안 설계](docs/ko-kr/architecture/security.md), [배포 및 릴리스 파이프라인](docs/ko-kr/architecture/distribution-and-release.md)
- [기여 가이드](CONTRIBUTING.md) — 빌드, 테스트, 패키징, 잠금 파일, 스킬 린트, 스키마 재생성

## 요구 사항

- **런타임(하나 선택)**:
  - [Node.js 22 LTS](https://nodejs.org/) 이상(npm용): Windows, macOS 및 Debian이나 Ubuntu 같은 glibc 기반 Linux(`x64`/`arm64`)에서 동작합니다.
  - [.NET 10 SDK](https://dotnet.microsoft.com/download) 이상(NuGet용): 플랫폼별 패키지(Windows, macOS, glibc 기반 Linux의 `x64`/`arm64`)는 자체 포함(Self-contained) 방식이므로 별도의 .NET 11 런타임이 필요하지 않습니다. Alpine Linux(musl)를 포함한 기타 플랫폼은 프레임워크 종속(Framework-dependent) 폴백을 사용하므로 .NET 11 런타임 이상이 필요합니다.
- 소스 코드에서 직접 빌드하려면 .NET 11 SDK가 필요합니다.
- YouTube 채널이 연결된 Google 계정과 직접 제어할 수 있는 Google Cloud 프로젝트가 필요합니다([Google Cloud 설정](docs/ko-kr/getting-started/google-cloud-setup.md) 참고).

## 설치

### npm으로 설치(Node.js 22+)

[npmjs.com](https://www.npmjs.com/package/@ytup/cli)에서 `@ytup/cli`를 전역으로 설치하면 `ytup` 명령어를 바로 사용할 수 있습니다.

```bash
npm install --global @ytup/cli
ytup --help
```

- 업데이트하려면 `npm update --global @ytup/cli`, 제거하려면 `npm uninstall --global @ytup/cli`를 실행합니다.
- 설치하지 않고 실행하려면 `npx -y @ytup/cli --help`를 사용합니다([설치하지 않고 실행하기](docs/ko-kr/getting-started/installation.md#설치하지-않고-실행하기) 참고).
- npm은 `postinstall` 스크립트를 실행하지 않고 `optionalDependencies`(`@ytup/*`)를 통해 현재 OS와 CPU에 맞는 자체 포함 네이티브 바이너리만 설치합니다.

### .NET으로 설치(.NET 10 SDK+)

[nuget.org](https://www.nuget.org/packages/ytup)에서 `ytup`을 전역 .NET 도구로 설치합니다.

```bash
dotnet tool install --global ytup
ytup --help
```

- 업데이트하려면 `dotnet tool update --global ytup`, 제거하려면 `dotnet tool uninstall --global ytup`을 실행합니다.
- 설치하지 않고 실행하려면(.NET 10 SDK 이상) `dnx ytup -- --help`를 사용합니다([설치하지 않고 실행하기](docs/ko-kr/getting-started/installation.md#설치하지-않고-실행하기) 참고).
- 셸에서 `ytup`을 찾지 못하면 새 터미널을 열고 `~/.dotnet/tools`가 `PATH`에 포함되어 있는지 확인하십시오.
- nuget.org 대신 로컬 클론 빌드를 테스트하려면 패키징 후 `dnx ytup --source ./artifacts/packages --prerelease -- --help`로 실행합니다(로컬 `dotnet tool` 및 npm 스모크 테스트 방법은 [기여 가이드](CONTRIBUTING.md) 참고).

두 설치 방식 모두 동일한 설정 폴더(`~/.ytup`)를 공유하므로 로그인 상태, 프로필, 업로드 기본값, 저장된 진행 상태가 자동으로 유지됩니다. 두 도구가 모두 설치되어 있으면 `PATH` 순서에 따라 실행되는 `ytup`이 결정됩니다.

## 빠른 시작

```bash
# 먼저 샘플로 체험해 보십시오(Google 설정이나 로그인 불필요)
ytup upload --meta samples/video.json --dry-run

# 최초 1회: 데스크톱 앱 OAuth 클라이언트를 생성한 뒤(docs/ko-kr/getting-started/google-cloud-setup.md) 실행
ytup auth init
ytup auth login

# 직접 만든 동영상을 업로드합니다(나머지 항목은 ytup이 질문합니다)
ytup upload --video my-video.mp4

# 업로드된 동영상의 메타데이터, 다국어 현지화, 썸네일, 자막, 재생목록 또는 공개 상태를 수정합니다
ytup update --video-id https://youtu.be/<video-id> --title "Updated title" --dry-run
```

- `upload --dry-run`은 클라이언트 보안 비밀번호 파일이나 로그인 없이도 동작합니다. `YTUP_HOME`이 비어 있는 상태에서 실행해도 업로드 계획을 출력하고 종료 코드 `0`으로 종료하며 설정 폴더에 아무것도 기록하지 않습니다. 반면 `update --dry-run`은 변경 전후 비교(Diff)를 표시하기 위해 로그인하여 동영상의 현재 값을 읽어 옵니다. 상태를 변경하는 `auth`(`init`, `logout`, `remove`) 및 `defaults`(`set`, `clear`) 명령어도 `--dry-run`을 지원하며, 에이전트 및 스크립트 워크플로에서는 `--json`으로 기계 판독 가능한 출력을 얻을 수 있습니다([스크립트와 자동화](docs/ko-kr/guides/automation.md) 참고).
- `ytup upload --video my-video.mp4` 단계는 샘플이 아니라 사용자 본인의 동영상을 대화형으로 업로드합니다. 샘플에는 맞춤 썸네일이 설정되어 있어 [인증된 채널](https://www.youtube.com/verify)이 필요하며, 미인증 채널에서 실행하면 썸네일 단계에서 중단되고 동영상은 비공개 상태로 남습니다.

## AI 에이전트 스킬

`ytup`은 [`skills/`](skills/) 아래에 네 개의 전문 AI 에이전트 스킬을 제공합니다. 각 스킬은 코딩 에이전트가 `--no-input`, `--dry-run`, `--json`을 활용해 OAuth 및 프로필 설정, 로컬 메타데이터 작성, 드라이 런 검증 기반의 안전한 업로드, 라이브 동영상 수정을 수행하도록 안내합니다.

| 스킬 | 설명 |
| --- | --- |
| [`ytup-setup`](skills/ytup-setup/README.ko-kr.md) | `ytup` 설치 상태를 확인하거나 설치하고, Google Cloud 데스크톱 OAuth 설정, 프로필 및 프로필별 업로드 기본값 관리, 인증 문제 해결을 안내합니다. |
| [`ytup-prepare`](skills/ytup-prepare/README.ko-kr.md) | API 할당량을 전혀 소비하지 않고 로컬에서 `video.json`, `description*.md`, 챕터, 태그, 자막, 다국어 `localizations`를 작성하고 유효성을 검사합니다. |
| [`ytup-upload`](skills/ytup-upload/README.ko-kr.md) | 대상 프로필과 채널을 확인하고 `upload --dry-run --json` 결과를 미리 본 뒤, 명시적 승인을 받아 동영상을 업로드, 예약 공개 또는 재개합니다. |
| [`ytup-update`](skills/ytup-update/README.ko-kr.md) | `update --dry-run --json`으로 변경 전후 비교와 할당량을 미리 보고 명시적 승인을 받은 뒤 업로드된 YouTube 동영상을 수정합니다. |

### GitHub Copilot CLI로 설치

이 리포지토리를 마켓플레이스로 추가한 뒤 전체 `ytup` 컬렉션 플러그인을 설치합니다.

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

또는 개별 스킬 플러그인(`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`)을 탐색하여 설치할 수도 있습니다.

```sh
copilot plugin marketplace browse ytup
copilot plugin install ytup-prepare@ytup
```

중복 설치를 방지하려면 전체 컬렉션(`ytup@ytup`)과 개별 플러그인 중 하나만 선택하십시오. `npx skills`, 로컬 체크아웃 및 **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor**, **Gemini CLI**에서의 기본 설치 방법은 [AI 에이전트와 함께 쓰기](docs/ko-kr/guides/ai-agent-skills.md)를 참고하십시오.

## 보안

- **OAuth 및 최소 권한(Least privilege)**: PKCE(S256), `state` 검증을 포함한 `127.0.0.1` 루프백 리디렉션, 5분 제한 시간으로 데스크톱 앱 클라이언트를 사용합니다. 기본적으로 `auth login`은 한 번의 로그인으로 업로드, 채널 표시, 자막, 재생목록, 게시까지 모두 처리할 수 있도록 `youtube.force-ssl`, `openid`, `email` 권한 범위(Scope)를 요청합니다. 비공개 업로드와 썸네일만 필요한 경우 `--upload-only`를 전달하면 `youtube.upload`, `youtube.readonly`, `openid`, `email`만 요청합니다. `ytup`은 `youtube`나 `youtubepartner` 권한을 절대 요청하지 않습니다.
- **토큰 및 파일 보호**: 토큰, 업로드 진행 상태, 프로필 구성, `client_secret.json`은 모두 `~/.ytup`에 저장됩니다(Windows에서는 DPAPI, 그 외 OS에서는 `0700` 폴더 내 `0600` 권한). `--verbose`를 사용하더라도 보안 정보는 절대 출력되지 않으며, 모든 입력 파일은 유형별 허용 목록과 설정 폴더 제외 규칙에 따라 검증됩니다.
- 자세한 내용은 [보안 설계](docs/ko-kr/architecture/security.md)를, 로그아웃이나 앱 제거 방법은 [액세스 취소](docs/ko-kr/getting-started/google-cloud-setup.md#액세스-취소)를 참고하십시오.

## 라이선스

[MIT](LICENSE)
