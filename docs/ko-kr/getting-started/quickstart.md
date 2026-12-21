# 빠른 시작

로그인 없이 로컬에서 업로드 계획을 미리 확인하고, 직접 만든 Google OAuth 클라이언트를 연결한 뒤, 터미널에서 첫 YouTube 동영상을 업로드하거나 수정해 보십시오.

## 1. `ytup` 설치

npm(Node.js 22+, .NET 런타임 불필요) 또는 .NET 전역 도구(.NET 10 SDK+) 중 하나를 선택하여 설치합니다.

<!-- tabs:install -->
<!-- tab:npm -->
```bash
npm install --global @ytup/cli
```
<!-- tab:.NET -->
```bash
dotnet tool install --global ytup
```
<!-- /tabs -->

기타 설치 방법, 플랫폼 세부 정보, 소스 코드 빌드는 [설치 방법](installation.md)을 참고하십시오.

## 2. 로그인 없이 업로드 미리보기

Google Cloud 프로젝트를 만들거나 `~/.ytup`에 아무것도 기록하지 않고도 메타데이터 유효성을 검사하고 업로드 계획, 필요한 권한 범위(Scope), 예상 할당량을 확인할 수 있습니다.

로컬 리포지토리 클론에서 실행하려면:

```bash
ytup upload --meta samples/video.json --dry-run
```

본인의 동영상 파일로 확인하려면:

```bash
ytup upload \
  --video my-video.mp4 \
  --title "My video" \
  --dry-run
```

`upload --dry-run`은 모든 항목의 유효성을 로컬에서 검사하고 예정된 단계를 출력한 뒤 종료 코드 `0`으로 종료하며, YouTube나 `~/.ytup`에 전혀 접근하지 않습니다.

## 3. Google Cloud OAuth 초기 설정

[Google Cloud 설정](google-cloud-setup.md)을 따라 Google Cloud 프로젝트에서 **데스크톱 앱(Desktop app)** OAuth 클라이언트를 생성하고 JSON 파일을 다운로드한 뒤, 클라이언트를 설치하고 로그인합니다.

```bash
ytup auth init
ytup auth login
ytup auth status
```

`ytup auth init`은 다운로드 폴더에서 가장 최근의 `client_secret*.json` 파일을 찾아 소유자 전용 권한으로 `~/.ytup/client_secret.json`에 설치하고 원본 다운로드 파일을 삭제합니다. `ytup auth login`은 브라우저를 열고 프로필 이름(기본값: `default`)을 물은 뒤 로그인을 진행합니다.

## 4. 첫 동영상 업로드

동영상 파일만 지정해 `ytup upload`를 실행하고 대화형 프롬프트에 응답합니다.

```bash
ytup upload --video my-video.mp4
```

`ytup`은 입력값의 유효성을 검사한 뒤 대상 프로필, 계정, 채널, 실행 단계, 할당량 요약을 보여 주고 확인을 요청합니다. 먼저 동영상을 **비공개**(private)로 업로드하고 썸네일, 자막, 재생목록을 첨부한 뒤 마지막에 최종 공개 상태나 예약 공개를 설정합니다. 중간에 오류가 발생하더라도 동영상은 비공개 상태로 남으며, 같은 명령어를 다시 실행하면 멈춘 지점부터 자동으로 재개합니다.

> **참고:** 미인증 YouTube 채널에서 리포지토리 샘플(`samples/video.json`)을 실행하면 맞춤 썸네일 단계에서 중단되고 동영상은 비공개 상태로 유지됩니다(맞춤 썸네일에는 [인증된 채널](https://www.youtube.com/verify)이 필요합니다).

대화형 프롬프트 대신 스키마로 검증된 JSON 파일로 업로드하려면 다음과 같이 실행합니다.

```bash
ytup schema --output ytup.schema.json
ytup validate video.json
ytup upload --video my-video.mp4 --meta video.json --dry-run
ytup upload --video my-video.mp4 --meta video.json
```

## 5. 업로드된 동영상 수정 미리보기

동영상을 업로드한 뒤에는 메타데이터, 다국어 현지화, 썸네일, 자막, 재생목록 또는 공개 상태 변경 내용을 적용하기 전에 미리 확인할 수 있습니다.

```bash
ytup update \
  --video-id https://youtu.be/<video-id> \
  --title "Updated title" \
  --dry-run
```

`upload --dry-run`과 달리 `update --dry-run`은 읽기 권한(`youtube.readonly`)으로 로그인하여 YouTube에서 현재 동영상 값을 가져온 뒤 변경 전후 비교(Diff)를 출력합니다.

## 다음 단계

- 전체 워크플로는 [동영상 업로드](../guides/uploading.md)와 [업로드된 동영상 수정](../guides/updating.md)을 참고하십시오.
- 여러 채널과 재사용 가능한 기본 설정을 구성하려면 [프로필과 업로드 기본값](../guides/profiles-and-defaults.md)을 살펴보십시오.
- 스크립트나 CI에서 업로드를 자동화하려면 [스크립트와 자동화](../guides/automation.md)를, 코딩 에이전트와 연동하려면 [AI 에이전트와 함께 쓰기](../guides/ai-agent-skills.md)를 참고하십시오.
