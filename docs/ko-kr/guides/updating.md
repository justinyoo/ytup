# 업로드된 동영상 수정

이미 업로드된 YouTube 동영상의 메타데이터, 다국어 현지화, 맞춤 썸네일, 자막, 재생목록 또는 공개 상태를 터미널에서 수정합니다. 실제 변경을 적용하기 전에 변경 전후 비교(Diff)와 예상 할당량을 확인할 수 있습니다.

## 자주 사용하는 워크플로

동영상 ID 또는 URL(`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/`, Studio URL)로 제목과 태그를 수정합니다.

```bash
ytup update \
  --video-id https://youtu.be/dQw4w9WgXcQ \
  --title "Updated title" \
  --tags dotnet ai
```

선택한 프로필에서 이전에 `ytup`으로 업로드한 로컬 파일에서 동영상 ID를 자동으로 찾습니다.

```bash
ytup update \
  --video demo.mp4 \
  --description-file description.md
```

업로드용 메타데이터 파일을 재사용하거나(`--video-id`를 지정하면 `"video"` 속성을 무시하며 변경되지 않은 썸네일과 자막은 건너뜁니다), 대화형 필드 선택 편집기를 엽니다.

```bash
# 업로드 메타데이터 파일 재사용
ytup update --video-id dQw4w9WgXcQ --meta video.json

# 대화형 필드 선택 편집기 실행
ytup update --video-id dQw4w9WgXcQ
```

아무것도 기록하지 않고 변경 전후 비교를 미리 봅니다(읽기 권한으로 로그인 필요).

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --title "New title" \
  --dry-run
```

특정 언어의 제목만 수정하거나(해당 언어의 설명과 다른 언어는 유지), 특정 언어를 제거합니다.

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

기존 비자동(Non-ASR) 자막 트랙을 교체(또는 새 트랙 추가)하고 재생목록 소속을 변경합니다.

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --caption ko=ko-fixed.srt \
  --playlist PLnew... \
  --remove-playlist PLold...
```

선택 필드를 비우거나 예약 공개를 취소합니다.

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --clear-description \
  --clear-tags
```

```bash
ytup update --video-id dQw4w9WgXcQ --privacy private
```

## 주요 동작 방식

- **지정한 필드만 변경**: `ytup update`는 `videos.list`로 동영상의 현재 메타데이터를 읽어 온 뒤 사용자가 지정한 필드만 병합합니다(**CLI 옵션 > `--meta` JSON > 현재 YouTube 값**). 변경된 부분만 단일 `videos.update` 호출(50단위)로 전송하며, 달라진 내용이 없으면 쓰기 요청 없이 정상 종료(`0`)합니다.
- **프로필 업로드 기본값 미적용**: `ytup defaults`는 `ytup upload`에만 적용되므로, 특정 필드 하나를 수정하더라도 업로드된 동영상의 기존 설정이 프로필 기본값으로 덮어쓰이지 않습니다.
- **`--meta` JSON 재사용**:
  - `--video-id`를 지정하면 파일의 `"video"` 속성은 무시됩니다(해당 로컬 동영상 파일이 더 이상 존재하지 않아도 문제없습니다).
  - 명령줄에서 `--video-id`와 `--video`를 모두 생략하면, 선택한 프로필의 업로드 진행 상태에서 `--meta` 파일의 `"video"` 속성을 기준으로 저장된 동영상 ID를 찾습니다.
  - `--meta`에 포함된 썸네일과 자막의 지문(Fingerprint)이 저장된 업로드 상태와 일치하면 자동으로 건너뜁니다. 강제로 다시 업로드하려면 `--force-thumbnail`을 전달하거나 명령줄에서 `--thumbnail` 또는 `--caption`을 직접 지정하십시오.
  - `--meta`에 `"description": ""` 또는 `"tags": []`를 설정하거나 `--clear-description`/`--clear-tags`를 전달하면 수정 시 해당 필드를 비웁니다.
- **언어별 다국어 현지화 병합**: 기존 언어의 제목만 수정하면 YouTube에 저장된 해당 언어의 설명이 그대로 유지되며(반대의 경우도 마찬가지), 다른 언어에도 영향을 주지 않습니다. 새 언어를 추가할 때는 제목과 설명을 모두 제공해야 합니다. `--remove-localization <lang>`은 마지막 비기본 다국어 항목 제거를 포함해 개별 언어를 삭제합니다. 자세한 내용은 [다국어 제목·설명 관리](localizations.md)를 참고하십시오.
- **자막과 재생목록**:
  - `--caption lang=file`은 일치하는 업로드된 자막 트랙이 있으면 `captions.update`(450단위, **20 MiB 제한**)로 교체하고, 없으면 `captions.insert`(400단위, 100 MiB 제한)로 새 트랙을 추가합니다. 자동 음성 인식(ASR) 자막 트랙은 무시되며 절대 교체하지 않습니다.
  - `--playlist`는 먼저 현재 소속 여부를 확인한 뒤(`playlistItems.list`) 아직 포함되어 있지 않은 재생목록에만 동영상을 추가합니다(각 50단위). `--remove-playlist`는 일치하는 항목을 `playlistItems.delete`로 제거합니다(각 50단위).
- **채널 불일치 경고**: 대상 동영상이 선택한 프로필에 로그인된 YouTube 채널과 다른 채널 소유인 경우 YouTube가 보통 HTTP 403으로 쓰기 요청을 거부하므로 `ytup`이 경고를 출력합니다(`--json` 출력에서는 `channelMismatch: true` 설정). 적용하기 전에 프로필을 전환하거나 `--profile <name>`을 지정하십시오.
- **예약 공개 취소**: `--publish-at` 없이 `--privacy private`(또는 `unlisted`/`public`)를 전달하면 기존 예약 공개가 취소됩니다. 공개 상태 옵션을 생략하면 기존 예약 공개가 유지됩니다.
- **최소 권한(Least privilege)**:
  - `--dry-run`에는 `youtube.readonly`만 필요합니다(자막을 검사할 때만 `youtube.force-ssl` 추가 필요).
  - 썸네일만 수정할 때는 `youtube.readonly`와 `youtube.upload`만 필요합니다.
  - 메타데이터, 다국어 현지화, 자막, 재생목록 쓰기 작업에는 `youtube.force-ssl`이 필요합니다.

전체 `update` 옵션 표는 [명령어 및 옵션](../reference/commands.md#update-명령어)을, 할당량 비용과 YouTube 제약 사항(예: 제목 테스트 및 비교 잠금)은 [YouTube API 제한과 할당량](../reference/limits-and-quota.md)을 참고하십시오.
