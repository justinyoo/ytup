# ytup 문서

[English](../README.md) | 한국어 | [日本語](../ja-jp/README.md) | [简体中文](../zh-cn/README.md) | [Español](../es-es/README.md) | [Português (Brasil)](../pt-br/README.md)

Diátaxis 프레임워크에 따라 정리된 `ytup` 문서입니다. 초기 설정으로 시작하고, 작업 중심 가이드를 따라 익히며, 레퍼런스 문서에서 정확한 명령어와 스키마 규칙을 찾거나, 아키텍처와 보안 설계를 살펴보십시오.

## 시작하기

- [빠른 시작](getting-started/quickstart.md) — `--dry-run` 미리보기, OAuth 클라이언트 설치, 로그인, 첫 업로드 및 수정 실행
- [설치 방법](getting-started/installation.md) — npm 또는 .NET으로 설치, 설치 없이 실행(`npx` / `dnx`), 소스 코드에서 직접 빌드
- [Google Cloud 설정](getting-started/google-cloud-setup.md) — 데스크톱 앱 OAuth 클라이언트 생성 및 설치, 다중 계정 구성, 로그인 문제 해결, 액세스 취소

## 가이드

- [동영상 업로드](guides/uploading.md) — 대화형 프롬프트, CLI 옵션, JSON 메타데이터, 업로드 재개, `--restart`
- [업로드된 동영상 수정](guides/updating.md) — 변경 전후 비교(Diff)를 통해 메타데이터, 다국어 현지화, 썸네일, 자막, 재생목록, 공개 상태 수정
- [플레이리스트 관리](guides/playlists.md) — 재생목록 조회, 확인, 생성, 수정 및 재생목록 동영상 추가, 제거, 순서 변경
- [프로필과 업로드 기본값](guides/profiles-and-defaults.md) — 프로필별 재사용 가능한 기본값으로 여러 Google 계정과 YouTube 채널 관리
- [다국어 제목·설명 관리](guides/localizations.md) — 다국어 메타데이터 작성, 병합, 수정, 제거
- [스크립트와 자동화](guides/automation.md) — `--no-input`, `--yes`, 범위 지정 `--dry-run`, 기계 판독 가능한 `--json` 출력, 종료 코드
- [AI 에이전트와 함께 쓰기](guides/ai-agent-skills.md) — GitHub Copilot CLI, Claude Code, Codex, Cursor, Gemini CLI에서 `ytup` 에이전트 스킬 설치 및 사용

## 레퍼런스

- [명령어 및 옵션](reference/commands.md) — 명령어별 옵션 표(`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), 공통 옵션, 환경 변수, 옵션 정렬 순서, 종료 코드
- [JSON 메타데이터와 스키마](reference/metadata-schema.md) — 메타데이터 파일 구조, 필드 병합 우선순위, 경로 해석, VS Code 스키마 자동 완성
- [YouTube API 제한과 할당량](reference/limits-and-quota.md) — 유효성 검사 규칙, 태그 및 설명 특이 사항, 자막 제한, 일일 할당량 및 OAuth 권한 범위 표, API 제약 사항

## 아키텍처 및 보안

- [아키텍처 개요](architecture/overview.md) — 리포지토리 구성 요소(`.NET`, `npm/`, `skills/`, `website/`), 업로드 및 수정 파이프라인, 취소 처리, 재개 상태, `--json`/`--dry-run` 설계, 테스트
- [보안 설계](architecture/security.md) — OAuth PKCE 및 `state`, 최소 권한, DPAPI/`0600` 저장소, 보안 정보 마스킹, `InputFileGuard`
- [배포 및 릴리스](architecture/distribution-and-release.md) — 공급망 보안, NuGet RID 및 npm 네이티브 패키징, CI/CD, Trusted Publishing, 멀티 에이전트 스킬 배포
