# JSON 메타데이터와 스키마

`ytup` 동영상 및 재생목록 JSON 메타데이터 형식, VS Code 스키마 자동 완성, 경로 해석, 값 병합 우선순위에 대한 레퍼런스입니다.

## 메타데이터 파일 예시

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "video": "demo.mp4",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    }
  },
  "thumbnail": "thumb.png",
  "captions": [
    { "lang": "en", "file": "en.srt", "name": "English" }
  ],
  "playlist": "PL...",
  "selfDeclaredMadeForKids": false,
  "containsSyntheticMedia": false,
  "publish": {
    "privacy": "public",
    "at": "2028-01-15T09:00:00+09:00"
  }
}
```

10초 테스트 동영상, 영어·한국어 설명, 한국어 다국어 현지화, 썸네일, 자막을 모두 포함한 완전한 동작 샘플이 [`samples/video.json`](../../../samples/video.json)에 커밋되어 있습니다. 업로드 전에 어떤 파일이든 로컬에서 검증할 수 있습니다.

```bash
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
```

## 스키마 필드

| 필드 | 타입 | 설명 |
| --- | --- | --- |
| `$schema` | `string` | 편집기 자동 완성과 유효성 검사를 위한 선택적 JSON Schema URL 또는 상대 경로. |
| `video` | `string` | 동영상 파일 경로. `--video`나 프롬프트로 제공하면 JSON에서 생략 가능하며, `ytup update`에서 `--video-id`를 지정하면 무시됩니다. |
| `title` | `string` | 동영상 제목(1~100자, `<` 및 `>` 사용 불가). |
| `description` | `string` | 인라인 설명 텍스트(최대 5,000자, `<` 및 `>` 사용 불가). `descriptionFile`과 함께 지정할 수 없습니다. |
| `descriptionFile` | `string` | `.txt` 또는 `.md` 설명 파일 경로(최대 64 KB). `description`과 함께 지정할 수 없습니다. |
| `tags` | `string[]` | 태그 목록(YouTube 합산 길이 최대 500자). |
| `category` | `string` | 숫자 카테고리 ID(예: `"28"`) 또는 잘 알려진 이름(예: `"Science & Technology"`). |
| `language` | `string` | BCP-47 언어 코드(예: `"en"`, `"ko"`, `"en-US"`). `snippet.defaultLanguage`와 `snippet.defaultAudioLanguage`를 모두 설정합니다. `localizations`를 지정하면 필수입니다. |
| `localizations` | `object` | 고유한 BCP-47 언어 코드를 `{ "title": string, "description"?: string, "descriptionFile"?: string }`에 매핑하는 객체. 모든 항목에 `title`과 `description`/`descriptionFile` 중 하나가 필수입니다. |
| `thumbnail` | `string` | 맞춤 `.jpg`, `.jpeg` 또는 `.png` 썸네일 파일 경로. |
| `captions` | `object[]` | `{ "lang": string, "file": string, "name"?: string }` 자막 트랙 배열. |
| `playlist` | `string` | 재생목록 ID 또는 `list=`가 포함된 URL. |
| `selfDeclaredMadeForKids` | `boolean` | `status.selfDeclaredMadeForKids`를 설정합니다. 지정하지 않으면 생략됩니다. |
| `containsSyntheticMedia` | `boolean` | `status.containsSyntheticMedia`를 설정합니다. 지정하지 않으면 생략됩니다. |
| `embeddable` | `boolean` | `status.embeddable`을 설정합니다. 지정하지 않으면 생략됩니다. |
| `publicStatsViewable` | `boolean` | `status.publicStatsViewable`을 설정합니다. 지정하지 않으면 생략됩니다. |
| `license` | `string` | `"youtube"` 또는 `"creativeCommon"`. 지정하지 않으면 생략됩니다. |
| `publish` | `object` | `{ "privacy"?: "private" \| "unlisted" \| "public", "at"?: string }`. 생략하면 `upload`는 동영상을 `private` 상태로 유지합니다. |

## 파싱 및 경로 해석

- **엄격한 속성 검사**: 알 수 없는 속성은 오류(종료 코드 `2`)로 처리되므로 `"titel"` 같은 오타를 즉시 잡아냅니다.
- **주석과 후행 쉼표**: JSONC 주석(`//`, `/* ... */`)과 후행 쉼표(Trailing comma)를 허용합니다.
- **다국어 키 안전성**: 중복된 `localizations` 키(대소문자만 다른 경우 포함)와 `null` 다국어 항목은 이전 값을 조용히 덮어쓰지 않고 파싱 단계에서 거부합니다.
- **상대 경로 해석**: JSON 메타데이터 파일 안의 상대 경로(`video`, `descriptionFile`, `localizations.<lang>.descriptionFile`, `thumbnail`, `captions[].file`)는 **해당 JSON 파일이 들어 있는 폴더**를 기준으로 해석됩니다. 명령줄에서 전달하거나 프롬프트에 입력한 상대 경로는 **현재 작업 디렉터리**를 기준으로 해석됩니다.
- **파일 크기와 보안**: 메타데이터 파일은 최대 1 MB로 제한되며 [`InputFileGuard`](../architecture/security.md#입력-파일)를 통해 열립니다.

## 값 병합 우선순위

### `ytup upload` 실행 시

값은 필드 단위로 다음 순서에 따라 병합됩니다.

**CLI 옵션 > JSON 메타데이터(`--meta`) > 대화형 프롬프트 > 프로필 업로드 기본값(`ytup defaults`) > 내장 기본값(`privacy: private`)**

- `description`과 `descriptionFile`은 하나의 필드로 취급됩니다. `--description`은 JSON이나 프로필 기본값의 `descriptionFile`을 덮어쓰며, 그 반대도 동일합니다.
- `localizations`는 대소문자를 구분하지 않고 언어별로 병합되며, 같은 언어 내에서는 `title`과 `description`/`descriptionFile`을 필드 단위로 병합합니다. 따라서 `--localized-title`은 JSON 항목의 제목만 덮어쓰고 기존 `descriptionFile`을 유지합니다.
- `--caption` 항목은 같은 언어의 JSON 항목을 대체하며 다른 언어의 트랙은 그대로 유지합니다.
- `--privacy`나 `--publish-at`은 `--privacy private`와 JSON 예약 시간을 섞는 대신 `publish` 설정 전체를 통째로 대체합니다.
- 모든 출처에서 지정되지 않은 선택 필드는 API 페이로드에서 생략되므로 YouTube 자체 기본값이 적용됩니다.

### `ytup update` 실행 시

**CLI 옵션 > JSON 메타데이터(`--meta`) > 현재 YouTube 값**(편집 플래그 없이 실행한 경우 **대화형 필드 선택 > 현재 YouTube 값**).

- `ytup update`에서는 프로필 업로드 기본값(`ytup defaults`)을 **절대** 적용하지 않습니다.
- `--meta`에 `"description": ""` 또는 `"tags": []`를 설정하면 YouTube의 해당 필드를 비웁니다.

### `ytup playlist create` 및 `ytup playlist update` 실행 시

- **`playlist create`**: **CLI 옵션 > JSON 메타데이터(`--meta`) > 대화형 프롬프트 > 내장 기본값(`privacy: private`)**.
- **`playlist update`**: **CLI 옵션 > JSON 메타데이터(`--meta`) > 현재 YouTube 값**. `--meta`에 `"description": ""` 또는 `"language": ""`를 설정하면 YouTube의 해당 필드를 비웁니다(`language` 비우기는 남은 다국어 현지화가 없을 때만 허용).
- `description`/`descriptionFile`과 `localizations`는 `upload` 및 `update`와 동일한 필드 단위 병합 규칙을 따릅니다. `ytup playlist` 명령어에는 프로필 업로드 기본값(`ytup defaults`)을 절대 적용하지 않습니다.

## 재생목록 메타데이터 JSON(`--meta`)

재생목록 명령어(`ytup playlist create`, `ytup playlist update`)는 YouTube의 재생목록 규칙(150자 제목, 선택적 다국어 설명, 사용 중단된 `tags` 제외)에 맞춘 전용 JSON Schema([`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json))를 사용합니다.

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json",
  "title": "Sample Playlist",
  "descriptionFile": "description.md",
  "privacy": "private",
  "language": "en",
  "localizations": {
    "ko": {
      "title": "샘플 재생목록",
      "descriptionFile": "description-ko.md"
    }
  }
}
```

동작하는 샘플 픽스처가 [`samples/playlist.json`](../../../samples/playlist.json)에 커밋되어 있습니다. YouTube에 연결하지 않고 로컬에서 유효성을 검사하고 미리 볼 수 있습니다.

```bash
ytup validate --playlist samples/playlist.json
ytup playlist create --meta samples/playlist.json --dry-run
```

| 필드 | 타입 | 설명 |
| --- | --- | --- |
| `$schema` | `string` | 편집기 자동 완성과 유효성 검사를 위한 선택적 JSON Schema URL 또는 상대 경로. |
| `title` | `string` | 재생목록 제목(1~150자, `<`, `>`, `U+2028` 사용 불가). `playlist create` 시 필수. |
| `description` | `string` | 인라인 설명(최대 5,000자, `<` 및 `>` 사용 불가). `descriptionFile`과 함께 지정할 수 없습니다. `playlist update`에서 `""`로 설정하면 필드를 비웁니다. |
| `descriptionFile` | `string` | `.txt` 또는 `.md` 설명 파일 경로(최대 64 KB, 해당 JSON 파일의 폴더를 기준으로 상대 경로 해석). `description`과 함께 지정할 수 없습니다. |
| `privacy` | `string` | `"private"`(생성 시 기본값), `"unlisted"` 또는 `"public"`. |
| `language` | `string` | BCP-47 언어 코드(`snippet.defaultLanguage`). `localizations`를 지정하면 필수입니다. 남은 다국어 현지화가 없을 때 `playlist update`에서 `""`로 설정하면 필드를 비웁니다. |
| `localizations` | `object` | 고유한 BCP-47 언어 코드를 `{ "title": string, "description"?: string, "descriptionFile"?: string }`에 매핑하는 객체. 모든 항목에 `title`이 필수이며, `description`과 `descriptionFile`은 선택 사항이고 함께 지정할 수 없습니다. |

## JSON Schema 사용 및 생성

각 스키마는 `System.Text.Json.Schema.JsonSchemaExporter`를 통해 C# `VideoMetadata`와 `PlaylistMetadata` 레코드에서 직접 생성되어 [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json)과 [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json)에 커밋됩니다(커밋된 파일 중 하나라도 모델과 어긋나면 테스트가 실패합니다).

로컬 파일을 먼저 생성하지 않고 편집기 자동 완성을 사용하려면 `"$schema"`에 호스팅 문서 URL(`https://justinyoo.github.io/ytup/schemas/ytup.schema.json` 또는 `https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json`)이나 GitHub 원본 URL을 지정하십시오.

오프라인에서 편집하거나 현재 설치된 `ytup` 버전에 정확히 맞추려면 로컬 사본을 생성합니다.

```bash
ytup schema --output ytup.schema.json
ytup schema --playlist --output ytup-playlist.schema.json
```
