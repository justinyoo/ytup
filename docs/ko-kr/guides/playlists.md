# 플레이리스트 관리

터미널에서 YouTube 재생목록(플레이리스트)을 조회, 확인, 생성, 수정하거나 포함된 동영상을 확인, 추가, 제거하고 순서를 변경할 수 있습니다. 모든 쓰기 작업은 변경 전후 비교(Diff)와 예상 할당량을 미리 보여 주며 최소 권한 OAuth 권한 범위(Scope)를 사용합니다.

> [!NOTE]
> `ytup`은 재생목록 삭제(`playlists.delete`) 기능을 의도적으로 포함하지 **않습니다**. `upload` 및 `update`와 마찬가지로 파괴적인 삭제 작업은 YouTube Studio에서만 수행합니다(`ytup playlist remove`는 재생목록에서 동영상 항목만 분리하며 동영상이나 재생목록 자체는 절대 삭제하지 않습니다).

## 재생목록 조회 및 확인

로그인된 채널이 소유한 재생목록을 조회합니다(`youtube.readonly`, 50개 페이지당 할당량 1단위).

```bash
ytup playlist list
ytup playlist list --privacy public --limit 10
ytup playlist list --json
```

재생목록 ID, `youtube.com/playlist?list=...` 또는 YouTube Studio URL로 재생목록의 메타데이터, 다국어 현지화, 동영상 항목을 확인합니다(`--limit`은 `--items`와 함께 사용해야 함).

```bash
ytup playlist show --playlist-id PL1234567890abcd

ytup playlist show \
  --playlist-id https://www.youtube.com/playlist?list=PL1234567890abcd \
  --items \
  --limit 25
```

각 항목 행에는 **1부터 시작하는 위치**(`#`), 제목, 동영상 ID, 공개 상태, 재생목록 항목 ID(`Item ID`, 중복 항목을 `playlist remove --item-id` 또는 `playlist move --item-id`로 구분할 때 유용)가 표시됩니다.

## 재생목록 생성

안내 프롬프트에 따라 제목, 선택적 설명, 공개 상태, 선택적 다국어 현지화를 입력하며 대화형으로 재생목록을 생성합니다.

```bash
ytup playlist create
```

또는 옵션을 직접 전달하고 먼저 `--dry-run`으로 로컬에서 미리 볼 수 있습니다(네트워크 호출과 `~/.ytup` 쓰기가 전혀 발생하지 않음).

```bash
ytup playlist create \
  --title ".NET Deep Dives" \
  --description-file playlist-desc.md \
  --privacy unlisted \
  --language en \
  --localized-title "ko=.NET 딥다이브" \
  --localized-description "ko=.NET 심화 영상 모음입니다." \
  --dry-run
```

대화형으로 확인하려면 `--dry-run`을 생략하고, 확인을 건너뛰려면 `--dry-run` 대신 `--yes`를 전달합니다(`--no-input`이나 `--json`과 함께 실행할 때는 필수). 재생목록 생성 시 `playlists.insert`(50단위, `youtube.force-ssl`)를 호출합니다. `--privacy`를 생략하면 기본값은 `private`입니다.

스키마로 검증되는 JSON 파일에 재생목록 메타데이터를 저장해 두고([`samples/playlist.json`](../../../samples/playlist.json) 및 [JSON 메타데이터와 스키마](../reference/metadata-schema.md#재생목록-메타데이터-json--meta) 참고) `playlist create`나 `playlist update`에 `--meta`로 전달할 수도 있습니다. CLI 플래그가 JSON 값보다 우선합니다.

```bash
ytup validate --playlist playlist.json

ytup playlist create \
  --meta playlist.json \
  --dry-run

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --meta playlist.json \
  --dry-run
```

## 재생목록 메타데이터 수정

`ytup playlist update`는 현재 재생목록 상태를 읽어 온 뒤(`playlists.list`, 1단위, `youtube.readonly`) 변경 전후 비교를 표시하고 단일 `playlists.update` 호출로 변경 사항을 적용합니다(50단위, `youtube.force-ssl`).

```bash
# 쓰기 없이 변경 내용 미리보기
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --title ".NET Deep Dives (2026)" \
  --privacy public \
  --dry-run

# 대화형 필드 선택 편집기 실행
ytup playlist update --playlist-id PL1234567890abcd
```

선택 필드(`--clear-description`, 또는 남은 다국어 현지화가 없을 때 `--clear-language`)를 비우거나 다국어 현지화를 병합·제거합니다.

```bash
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --clear-description

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --localized-title "ja=.NET ディープダイブ" \
  --remove-localization ko
```

- **변경하지 않은 필드 자동 보존**: YouTube의 `playlists.update`는 요청에서 생략된 `description`, `defaultLanguage`, `localizations`를 모두 초기화합니다(`part`에서 `localizations`를 생략한 경우에도 마찬가지). `ytup`은 항상 실시간 재생목록을 먼저 읽고 변경하지 않은 필드를 다시 전송하므로 제목이나 공개 상태를 수정해도 기존 설명이나 번역이 지워지지 않습니다.
- **변경 없음(No-op) 감지**: 요청한 값이 이미 YouTube와 일치하면 쓰기 할당량을 소비하지 않고 종료 코드 `0`으로 종료합니다.
- **채널 불일치 경고**: 재생목록이 활성 프로필과 다른 채널에 속해 있으면 쓰기를 시도하기 전에 경고를 출력합니다(`--json` 출력에서는 `channelMismatch: true` 설정).

## 재생목록 내 동영상 관리

`add`와 `move`에 지정하는 `--position` 값은 **1부터 시작**(`1` = 첫 번째 동영상)하며, YouTube Studio에서 재생목록의 **정렬 순서**(Ordering)가 **수동**(Manual)으로 설정되어 있을 때만 적용됩니다.

하나 이상의 동영상을 재생목록에 추가합니다(`playlistItems.insert`, 추가된 동영상당 50단위). 이미 재생목록에 들어 있는 동영상은 기본적으로 건너뛰며, 중복 항목을 추가로 삽입하려면 `--allow-duplicates`를 전달합니다. 여러 동영상과 함께 `--position`을 전달하면 해당 위치부터 순차적으로 삽입합니다.

```bash
ytup playlist add \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ https://youtu.be/abcDEF123_- \
  --position 1 \
  --dry-run
```

`--video-id`(재생목록 내 해당 동영상의 모든 항목 제거) 또는 `playlist show --items`에서 확인한 특정 `--item-id`로 동영상을 제거합니다.

```bash
ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ \
  --dry-run

ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --item-id UEx1234567890 \
  --yes --no-input
```

동영상을 새로운 **1부터 시작하는** 위치로 이동합니다(`playlistItems.update`, 50단위, 기존 항목 메모가 보존되도록 `part=snippet`만 전송).

```bash
ytup playlist move \
  --playlist-id PL1234567890abcd \
  --video-id abcDEF123_- \
  --position 1 \
  --dry-run
```

같은 동영상이 재생목록에 여러 번 포함되어 있으면 `playlist move`가 일치하는 위치와 항목 ID 목록을 표시하고 `--item-id <id>`를 전달하도록 안내합니다.

## 주요 제약 사항

- **1부터 시작하는 위치**: `playlist show --items`, `playlist add --position`, `playlist move --position`은 모두 1부터 시작하는 위치(`1` = 첫 번째 동영상)를 사용합니다. `ytup`은 내부적으로 YouTube의 0부터 시작하는 `snippet.position`으로 변환합니다.
- **위치 지정 시 수동 정렬 필요**: YouTube Studio에서 재생목록의 **정렬 순서**(Ordering)가 **수동**(Manual)으로 설정되어 있을 때만 `add` 및 `move`의 `--position`이 적용됩니다.
- **재생목록 제목 길이 제한**: 1~**150자**(동영상은 100자)이며 `<`, `>`, 유니코드 줄 구분자(`U+2028`)는 사용할 수 없습니다.
- **재생목록 키워드 태그**: YouTube Data API v3에서 사용 중단(Deprecated)되어 더 이상 지원되지 않으므로 `ytup`은 `playlist` 명령어에 `--tags` 플래그를 제공하지 않습니다.
- **표준 사용자 재생목록만 수정 가능**: YouTube는 표준 사용자 재생목록(`PL` 접두사)과 레거시 즐겨찾기(`FL` 접두사)에만 `playlists.update`를 허용합니다. 시스템 재생목록을 수정하거나 항목을 제거하면 `playlistOperationUnsupported` 오류로 실패합니다.

모든 `playlist` 하위 명령어와 플래그는 [명령어 및 옵션](../reference/commands.md#playlist-명령어)을, 유효성 검사 규칙과 할당량 비용은 [YouTube API 제한과 할당량](../reference/limits-and-quota.md)을 참고하십시오.
