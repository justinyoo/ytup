# 동영상 업로드

대화형 프롬프트, 명령줄 옵션 또는 JSON 메타데이터 파일을 사용하여 YouTube 동영상을 업로드, 구성, 게시하거나 예약 공개할 수 있습니다. 중간에 실패하더라도 단계별 자동 재개 기능을 제공합니다.

모든 업로드는 먼저 YouTube 제한 사항에 맞춰 로컬에서 유효성을 검사한 뒤 **비공개**(private)로 업로드합니다. 이어서 썸네일, 자막, 재생목록을 적용하고, 마지막 단계에서만 `unlisted`, `public` 또는 예약 공개로 전환합니다. 어느 단계에서든 오류가 발생하거나 중단되면 동영상은 비공개 상태를 유지합니다.

## 대화형 모드

메타데이터 플래그 없이 `ytup upload`를 실행하면 모든 항목을 단계별로 안내받을 수 있습니다.

```bash
ytup upload
```

- 동영상 파일만 전달하면(`ytup upload --video demo.mp4`) 파일 경로 질문을 건너뛰고 나머지 항목(제목, 설명, 태그, 썸네일, 자막, 선택적 다국어 제목·설명, 공개 상태 또는 예약 공개)을 묻습니다.
- 설명 입력 시 `$VISUAL` 또는 `$EDITOR`가 열리며, 설정되어 있지 않으면 Windows에서는 메모장(Notepad), 그 외 OS에서는 `nano` 또는 `vi`가 열립니다. 편집기가 즉시 제어권을 반환하는 경우(예: `--wait` 옵션 없는 VS Code나 탭 기능이 켜진 메모장)에는 Enter 키를 누를 때까지 `ytup`이 대기합니다.
- 다국어 현지화를 선택하면 프로필 기본값에 아직 설정되어 있지 않은 경우 기본 `language`를 먼저 묻고, 각 언어의 코드, 제목, 필수 설명(편집기에서 작성하거나 `.txt`/`.md` 파일에서 읽기)을 차례로 묻습니다.
- 프로필에 [업로드 기본값](profiles-and-defaults.md#프로필-업로드-기본값)이 설정되어 있으면 편집기 열기를 거절할 때 기본 설명이 유지되고, 편집기를 열면 기본 설명이 수정 가능한 템플릿으로 미리 채워집니다. 태그를 비워 두면 기본 태그가 유지되며, 공개 상태 선택 목록의 첫 번째 항목으로 기본 공개 상태가 표시됩니다.
- 업로드를 시작하기 전에 `ytup`은 대상 프로필, 계정, 채널, 실행 단계, 필요한 권한 범위(Scope), 예상 할당량을 요약해 보여 주고 확인을 요청합니다.

## 명령줄 옵션

일회성 업로드나 셸 스크립트에서는 명령줄에서 메타데이터를 바로 전달할 수 있습니다.

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --tags dotnet ai \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-description-file ko=description-ko.md \
  --thumbnail thumb.png \
  --caption en=en.srt ko=ko.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2028-01-15T09:00:00+09:00
```

- GitHub에서 이 문서를 보고 있다면 PowerShell에서는 줄 끝의 `\` 줄 바꿈 기호를 백틱(`` ` ``)으로 바꾸거나 명령어를 한 줄로 입력하십시오(문서 웹사이트에서는 **PowerShell** 탭으로 전환할 수 있습니다).
- 단축 옵션은 `-v`(`--video`), `-m`(`--meta`), `-t`(`--title`), `-d`(`--description`), `-y`(`--yes`)입니다.
- `--tags`, `--caption`, `--localized-title`, `--localized-description`, `--localized-description-file`은 공백으로 구분된 여러 값을 받거나 플래그를 반복해서 지정할 수 있습니다. 태그는 쉼표로 구분할 수도 있으며, 공백이 포함된 값은 따옴표로 감싸십시오.
- `--publish-at`에는 미래 시점을 지정해야 합니다(UTC 오프셋을 생략하면 로컬 시간으로 해석합니다). YouTube 예약 공개는 공개(public) 게시에만 사용할 수 있습니다.
- `--video` 외에 메타데이터 플래그를 하나 이상 전달하면 `ytup`은 아직 누락된 필수 값(동영상 파일, 제목, 그리고 `localizations`가 설정되었는데 프로필 기본값에 없는 경우 `language`)만 질문합니다.

모든 `upload` 옵션은 [명령어 및 옵션](../reference/commands.md#upload-명령어)을 참고하십시오.

## JSON 메타데이터

재사용 가능한 업로드 메타데이터를 JSON 파일로 저장하면 VS Code에서 스키마 기반 유효성 검사와 자동 완성을 활용할 수 있습니다.

```bash
# 선택 사항: 할당량 0으로 로컬에서 유효성 검사
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
ytup upload --video demo.mp4 --meta video.json
```

CLI 옵션은 필드 단위로 JSON 메타데이터보다 우선하며, 두 값 모두 프로필 업로드 기본값보다 우선합니다. 전체 스키마 예시, 병합 우선순위, 경로 해석 규칙은 [JSON 메타데이터와 스키마](../reference/metadata-schema.md)를 참고하십시오.

[`samples/`](../../../samples/) 폴더에 포함된 리포지토리 내장 샘플(10초 테스트 동영상, 다국어 설명, 썸네일, 자막 포함)로 바로 체험해 볼 수 있습니다.

```bash
ytup upload --meta samples/video.json --dry-run
```

## 업로드 재개와 `--restart`

프롬프트나 작업 진행 중 언제든 Ctrl+C를 누르면 종료 코드 `130`으로 깔끔하게 중단됩니다. 명령어가 즉시 멈추지 않으면 0.5초 후 Ctrl+C를 한 번 더 눌러 즉시 종료할 수 있습니다.

`ytup`은 각 단계가 완료될 때마다 프로필별로 격리된 위치에 업로드 진행 상태를 저장합니다.

- **실패 또는 Ctrl+C 이후 재개**: 원인을 해결한 뒤(예: 맞춤 썸네일을 위한 채널 인증 완료 또는 네트워크 복구) 동일한 명령어를 그대로 다시 실행합니다. 이미 완료된 단계는 건너뛰며, 중단된 파일 전송은 저장된 재개 가능한 업로드(Resumable upload) 세션에서 이어서 진행합니다.
- **중복 업로드 방지**: 해당 파일과 프로필의 모든 단계가 이미 완료되어 있다면 `ytup`은 중복 업로드를 수행하지 않고 기존 동영상 URL을 출력한 뒤 종료 코드 `0`으로 종료합니다.
- **이미 업로드된 파일의 메타데이터 변경**: `title`, `description`, `tags`, `category`, `language`, `localizations` 또는 상태 플래그를 수정한 뒤 `ytup upload`를 다시 실행하면, `ytup`은 변경 사항이 적용되지 않았음을 경고하고 이를 반영할 수 있는 `ytup update` 명령어를 안내합니다.
- **`--restart`로 새 업로드 시작**: 저장된 진행 상태를 무시하고 해당 파일을 완전히 새로운 동영상으로 업로드합니다(기존 동영상은 YouTube에 그대로 남습니다). 저장된 진행 상태는 실제 업로드가 시작되기 직전에만 삭제되므로, `--restart --dry-run`을 실행하거나 확인 프롬프트에서 거절하면 기존 진행 상태가 그대로 보존됩니다.

유효성 검사 규칙과 할당량 세부 사항은 [YouTube API 제한과 할당량](../reference/limits-and-quota.md)을, 재개 가능한 업로드 파이프라인의 내부 동작은 [아키텍처 개요](../architecture/overview.md#업로드-흐름)를 참고하십시오.
