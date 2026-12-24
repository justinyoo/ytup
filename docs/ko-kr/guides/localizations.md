# 다국어 제목·설명 관리

`localizations`를 사용해 한 번의 업로드로 다국어 제목과 설명을 함께 게시하고, 나중에 `ytup update`로 언어를 병합하거나 제거할 수 있습니다.

## 필수 기본 언어

`localizations`가 비어 있지 않으면 YouTube 정책상 동영상의 기본 언어(`language`)를 반드시 설정해야 합니다. `language`는 `en`, `ko`, `en-US` 같은 BCP-47 코드로 `snippet.defaultLanguage`와 `snippet.defaultAudioLanguage`를 모두 설정합니다.

- `language`는 `--language`, `--meta` JSON의 `"language"`, 또는 `ytup defaults set --language <code>` 중 하나로 지정할 수 있습니다.
- `localizations`가 설정된 상태에서 `language`를 생략하면 `ytup validate`에서는 **경고**(나중에 `--language`나 프로필 기본값으로 보완할 수 있기 때문)를, `ytup upload`에서는 **오류**를 발생시킵니다.
- `localizations` 아래의 각 키는 대소문자를 구분하지 않고 고유한 BCP-47 언어 코드여야 하며 `language`와 달라야 합니다.

## JSON으로 다국어 현지화 작성

메타데이터 파일에 `localizations` 맵을 추가합니다. 모든 언어 항목에는 `title`(1~100자)과 함께 `description` 또는 `descriptionFile` 중 하나(둘 다 지정 불가, 1~5,000자, 비어 있지 않은 문자열)가 필수입니다.

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    },
    "ja": {
      "title": ".NET で AI アプリを構築する",
      "description": ".NET と YouTube Data API を使ったデモ動画です。"
    }
  }
}
```

- 상대 경로로 지정한 `descriptionFile`은 해당 JSON 파일이 있는 폴더를 기준으로 해석됩니다.
- 중복된 언어 키(`ko`와 `KO`처럼 대소문자만 다른 경우 포함)와 `null` 항목은 파싱 단계에서 거부됩니다.
- `localizations`는 동일한 `videos.insert` 업로드 요청에 함께 전송되므로 **추가 할당량이 0단위**입니다.

## 명령줄에서 다국어 현지화 전달

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-title "ja=.NET で AI アプリを構築する" \
  --localized-description-file ko=description-ko.md \
  --localized-description "ja=.NET を使った AI アプリのデモです。"
```

- `--localized-title`, `--localized-description`, `--localized-description-file`은 플래그를 반복하거나 공백으로 구분된 여러 `lang=value` 쌍을 전달할 수 있습니다.
- CLI 플래그는 `--meta` JSON과 언어별(대소문자 구분 없음)로 병합되고, 같은 언어 안에서는 필드 단위로 병합됩니다. 따라서 `--localized-title "ko=..."`를 지정하면 JSON 항목의 한국어 제목만 덮어쓰고 기존 `descriptionFile`은 그대로 유지됩니다.
- 하나의 명령어에서 같은 언어에 `--localized-description`과 `--localized-description-file`을 함께 지정하지 마십시오.

## 업로드된 동영상의 다국어 현지화 수정 및 제거

`ytup update`를 사용하면 다른 언어에 영향을 주지 않고 특정 언어를 추가, 수정, 제거할 수 있습니다.

한국어 제목만 수정하는 예시입니다(기존 한국어 설명과 다른 언어 유지).

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

새 언어를 추가하는 예시입니다(제목과 설명 모두 필요).

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ja=新しいタイトル" \
  --localized-description-file ja=description-ja.md
```

언어를 제거하는 예시입니다(마지막 비기본 다국어 항목 제거 포함).

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

`ytup`은 `videos.list`로 받아 온 현재 YouTube 다국어 정보 위에 변경 내용을 병합합니다. 마지막 비기본 다국어 항목을 제거할 때는 YouTube가 빈 `{}` 맵을 무시하는 문제를 피하기 위해 기본 언어 항목만 포함한 맵을 전송하여 삭제를 확실히 반영합니다.

## 재생목록 다국어 현지화

`ytup playlist create`와 `ytup playlist update`는 동일한 `--language`, `--localized-title`, `--localized-description`, `--localized-description-file` 옵션(및 `--meta`를 통한 대응 JSON 필드)을 지원하며, `ytup playlist update`에서는 `--remove-localization`도 지원합니다.

- 재생목록 제목(기본 및 다국어)은 **1~150자**까지 허용하며 `<`, `>`, 유니코드 줄 구분자(`U+2028`)는 사용할 수 없습니다.
- 다국어 재생목록 설명은 **선택 사항**입니다(생략하면 빈 설명으로 저장됨).
- `ytup playlist update`는 항상 실시간 재생목록을 먼저 읽고 변경하지 않은 다국어 현지화를 보존하므로 다른 필드를 수정해도 기존 번역이 지워지지 않습니다. 자세한 내용은 [플레이리스트 관리](playlists.md)를 참고하십시오.

## 유효성 검사 규칙과 YouTube API 제약 사항

- **멀티바이트 설명 길이**: 최신 YouTube 문서는 5,000자 제한을 명시하고 있지만, 이전 API 문서는 5,000 UTF-8 바이트(한글/일본어/중국어 약 1,666자)를 명시했습니다. `ytup`은 기본 설명과 다국어 설명 모두 5,000자를 초과하면 오류를, 5,000 UTF-8 바이트를 초과하면 경고를 표시합니다.
- **`<` 및 `>` 사용 불가**: 다국어 제목과 설명에는 꺾쇠괄호를 사용할 수 없습니다.
- **YouTube Data API v3에서 지원하지 않는 기능**: 다국어 더빙 오디오 트랙, 언어별 썸네일, 언어별 태그는 공개 YouTube Data API v3 엔드포인트가 없으므로 데스크톱 YouTube Studio에서 직접 설정해야 합니다.

모든 제한 사항은 [YouTube API 제한과 할당량](../reference/limits-and-quota.md)을 참고하십시오.
