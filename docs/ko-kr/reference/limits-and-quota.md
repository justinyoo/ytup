# YouTube API 제한과 할당량

`ytup`이 적용하는 모든 로컬 유효성 검사 규칙, YouTube Data API v3 할당량과 OAuth 권한 범위(Scope) 비용, 플랫폼 특이 사항, 미지원 기능을 한곳에 정리한 레퍼런스입니다.

## 로컬 유효성 검사 규칙

`ytup validate`(`--playlist` 포함), `ytup upload`, `ytup upload --dry-run`, `ytup playlist`는 API 할당량을 소비하기 전에 다음 항목을 검사합니다(`ytup update`와 `ytup playlist update`는 수정 대상 필드에 동일한 제약을 적용합니다).

| 필드 | 필수 규칙(오류) | 경고 및 참고 사항 |
| --- | --- | --- |
| `video` | `upload` 시 필수. 파일 존재, 허용된 동영상 확장자, 최대 **256 GB**. | `validate`에서는 생략 시 경고(`--video`로 전달 가능). |
| `title` | `upload` 시 필수. **1~100자**, `<` 및 `>` 사용 불가. | |
| `description` / `descriptionFile` | 최대 **5,000자**(유니코드 코드 포인트 기준), `<` 및 `>` 사용 불가. `.txt` 또는 `.md` 파일 최대 **64 KB**. 단일 출처에서 동시 지정 불가. | **5,000 UTF-8 바이트**(한글/일본어/중국어 약 1,666자) 초과 시 경고. [설명 길이 제한 참고](#youtube-api-특이-사항)를 확인하십시오. |
| `tags` | YouTube 공식 기준 합산 길이 최대 **500자**: 태그 사이 쉼표(+1자) 및 공백이 포함된 태그의 따옴표(+2자) 포함. 태그 내부에 `<`, `>`, `,` 사용 불가. | YouTube가 수락하지만 **조용히 제거**하는 태그에 대해 경고: **100자** 초과, 단일 ASCII 또는 Latin-1 문자(예: `a`), 중복 태그(대소문자만 다른 중복도 제거될 수 있음). |
| `thumbnail` | 유효한 JPEG 또는 PNG 파일 시그니처를 가진 `.jpg`, `.jpeg`, `.png`. 최대 **50 MB**, Movies 카테고리(`30`)는 **2 MB**. | [인증된 YouTube 채널](https://www.youtube.com/verify)이 필요합니다. |
| `captions` | 유효한 BCP-47 `lang`. 확장자 `.srt`, `.vtt`, `.sbv`, `.sub`, `.ttml`, `.dfxp`, `.scc`, `.smi`, `.sami`, `.stl`, `.cap`. 최대 **100 MiB**(`captions.insert`) 또는 **20 MiB**(`captions.update`). 고유한 `(lang, name)` 쌍. 선택적 `name` 최대 **150자**. | `captions.update`는 자동(ASR) 자막 트랙을 교체할 수 없습니다. |
| `category` | 숫자 ID(예: `"28"`) 또는 잘 알려진 카테고리 이름(예: `"Science & Technology"`). | 선택 사항. 미지정 시 YouTube 기본값이 적용됩니다. |
| `language` | BCP-47 패턴(`^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$`, 예: `ko`, `en-US`). `localizations`가 비어 있지 않으면 필수. | `upload`에서는 오류, `validate`에서는 경고(`--language`나 `ytup defaults`로 공급 가능). |
| `localizations` | 대소문자를 구분하지 않고 고유한 BCP-47 키, 각 키는 `language`와 달라야 함. 모든 항목에 `title`(1~100자, `<>` 불가)과 `description` 또는 `descriptionFile` 중 하나(동시 지정 불가, 1~5,000자, 공백 전용 불가, `<>` 불가) 필수. | 각 다국어 설명도 5,000 UTF-8 바이트 초과 시 경고. 동일한 `videos.insert` 호출로 전송됨(추가 할당량 0단위). |
| `playlist` | 유효한 재생목록 ID 형식, `list` 쿼리 매개변수가 있는 URL 또는 Studio 재생목록 URL(`studio.youtube.com/playlist/<id>/...`). | |
| 재생목록 `title`(`ytup playlist`) | `playlist create` 시 필수. **1~150자**, `<`, `>`, 유니코드 줄 구분자(`U+2028`) 사용 불가. | 기본 및 다국어 재생목록 제목 모두에 적용됩니다. |
| 재생목록 `localizations`(`ytup playlist`) | 대소문자를 구분하지 않고 고유한 BCP-47 키, 각 키는 `language`와 달라야 함. 모든 항목에 `title`(1~150자) 필수, `description`/`descriptionFile`은 선택 사항(0~5,000자, `<>` 불가). | 비어 있지 않으면 `language`(`snippet.defaultLanguage`)가 필수입니다. 각 다국어 설명도 5,000 UTF-8 바이트를 초과하면 경고합니다. |
| 재생목록 `--position`(`add`/`move`) | **1부터 시작하는** 정수(`1` 이상, `1` = 첫 번째 동영상). `move`에서는 현재 항목 수를 초과할 수 없음. | `add`에서 위치가 현재 항목 수 + 1을 초과하면 경고합니다. YouTube Studio에서 수동(Manual) 정렬이 필요합니다. |
| `publish.at` | 미래 시점이어야 함(ISO 8601, 오프셋 생략 시 로컬 시간). `publish.privacy`는 `public`이거나 미지정이어야 함. | YouTube 예약 공개는 공개(public) 게시에만 지원되며 UTC RFC 3339(`Z`) 형식으로 전송됩니다. |
| 메타데이터 파일(`--meta`) | 유효한 JSON/JSONC, 최대 **1 MB**, 알 수 없는 속성 금지(동영상: `ytup.schema.json`, 재생목록: `ytup-playlist.schema.json`). | `InputFileGuard`를 통해 열립니다. `ytup validate [--playlist]`로 로컬에서 검사할 수 있습니다. |

오류가 발생하면 명령어가 종료 코드 `2`로 중단됩니다. 경고는 요약 이전에 표시되며 업로드, 수정 또는 재생목록 명령어를 중단하지 않습니다.

## API 호출, 권한 범위 및 일일 할당량

YouTube Data API 할당량은 **Google Cloud 프로젝트 단위**로 집계됩니다.

- **`videos.insert` 버킷**: 기본 **하루 100회 호출**(2026년 6월부터 별도 버킷으로 분리됨). `videos.insert`에 `localizations`를 포함해도 추가 할당량이 들지 않습니다.
- **공유 일일 버킷**: 그 외 모든 메서드 합산 **하루 10,000단위**. `ytup`은 요약과 `--json` 출력에 예정된 단계의 정확한 예상 할당량을 표시합니다.

| API 호출 | 사용 권한 범위 | 할당량 |
| --- | --- | --- |
| `channels.list` | `youtube.readonly` 또는 `youtube.force-ssl` | 1단위(로그인 시 채널 제목과 핸들을 캐시하기 위해 1회 실행) |
| `videos.insert` | `youtube.upload` 또는 `youtube.force-ssl` | 전용 버킷: 하루 100회 중 1회 |
| `videos.list` | `youtube.readonly` 또는 `youtube.force-ssl` | 1단위 |
| `videos.update` | `youtube.force-ssl` | 50단위 |
| `thumbnails.set` | `youtube.upload` 또는 `youtube.force-ssl` | 50단위 |
| `captions.list` | `youtube.force-ssl` | 50단위 |
| `captions.insert` | `youtube.force-ssl` | 400단위 |
| `captions.update` | `youtube.force-ssl` | 450단위 |
| `playlists.list` | `youtube.readonly` 또는 `youtube.force-ssl` | 페이지당 1단위(최대 50개) |
| `playlists.insert` | `youtube.force-ssl` | 50단위 |
| `playlists.update` | `youtube.force-ssl` | 50단위 |
| `playlistItems.list` | `youtube.readonly` 또는 `youtube.force-ssl` | 페이지당 1단위(최대 50개) |
| `playlistItems.insert` | `youtube.force-ssl` | 50단위 |
| `playlistItems.update` | `youtube.force-ssl` | 50단위 |
| `playlistItems.delete` | `youtube.force-ssl` | 50단위 |

## YouTube API 특이 사항

- **설명 길이 제한(문자 수 vs. UTF-8 바이트)**: 2026년 11월까지의 이전 YouTube Data API 문서는 5,000바이트를 명시했지만, 2026년 12월 3일에 업데이트된 레퍼런스에서는 동작 변경 기록 없이 YouTube 고객센터와 동일하게 5,000자로 변경되었습니다. 따라서 `ytup`은 5,000자 초과 시 오류를, 5,000 UTF-8 바이트 초과 시 경고를 표시하며, YouTube가 `invalidDescription`을 반환하면 5,000바이트 이내로 줄이도록 안내합니다.
- **조용한 태그 필터링**: YouTube는 필터링 전에 합산 500자 제한을 먼저 검사한 뒤, 100자를 초과하는 태그, 단일 문자 ASCII/Latin-1 태그, 중복 태그를 조용히 삭제합니다. `ytup`은 이러한 태그에 대해 사전에 경고를 표시합니다.
- **맞춤 썸네일 용량 및 인증**: 2026년 9월 14일부터 맞춤 썸네일은 최대 50 MB(Movies 카테고리는 2 MB)까지 허용되며 인증된 채널이 필요합니다. YouTube가 썸네일을 거부하면 `ytup`이 해결 방법을 안내합니다.
- **자막 교체 제한**: `captions.update`는 **20 MiB** 미디어 제한을 적용하며(20 MiB 초과~100 MiB 파일은 HTTP 503으로 실패) 자동 음성 인식(`ASR`) 트랙 교체 시 HTTP 403으로 거부합니다. `ytup update`는 로컬에서 20 MiB 제한을 검사하고 ASR 트랙은 건너뜁니다.
- **제목 테스트 및 비교(Title Test & Compare) 잠금**: YouTube Studio에서 제목 테스트 및 비교 실험이 진행 중일 때는 `snippet.title` 수정이 `UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE` 오류로 실패합니다. `ytup`은 이 오류를 실행 가능한 안내 문구로 변환해 표시합니다.
- **예약 공개 상태**: `status.publishAt`은 `privacyStatus: private` 및 미래 UTC 타임스탬프와 함께 지정할 때만 유효합니다.
- **재생목록 수정 시 필드 초기화**: `playlists.update`는 항상 `snippet.title`을 요구하며, 생략된 `snippet.description`, `snippet.defaultLanguage`, `localizations`를 모두 **초기화**합니다(`part`에서 `localizations`를 생략한 경우에도 마찬가지). 따라서 `ytup playlist update`는 항상 실시간 재생목록을 먼저 읽고 변경하지 않은 필드를 다시 전송합니다.
- **재생목록 키워드 태그 사용 중단**: `playlists.snippet.tags`는 사용 중단(Deprecated)되어 YouTube에서 무시하므로 `ytup playlist`는 `--tags`를 지원하지 않습니다.
- **재생목록 항목 정렬(`--position` / `move`)**: `playlistItems.insert`/`update`에서 `snippet.position`을 설정하거나 변경하는 기능은 YouTube Studio에서 재생목록의 **정렬 순서**(Ordering)가 **수동**(Manual)으로 설정되어 있을 때만 동작합니다. `ytup playlist move`는 기존 `contentDetails.note` 값을 보존하기 위해 `part=snippet`만 전송합니다.
- **수정 가능한 재생목록**: 표준 사용자 재생목록(`PL` 접두사)과 레거시 즐겨찾기(`FL` 접두사)만 수정할 수 있으며, 시스템 재생목록은 `playlistOperationUnsupported`를 반환합니다. `playlists.delete`는 `ytup`에서 의도적으로 제외했습니다.
- **테스트 상태 7일 토큰 만료**: Google OAuth 동의 화면이 **테스트**(Testing) 상태인 동안 Google은 7일 후 리프레시 토큰을 만료시킵니다(`invalid_grant`). `ytup`은 이를 감지해 `ytup auth login`을 다시 실행하도록 안내합니다.

## 공개 YouTube Data API v3에서 지원하지 않는 기능

다음 기능은 공개 YouTube Data API v3 엔드포인트가 없으므로(디스커버리 리비전 `20261218` 및 `Google.Apis.YouTube.v3` 1.79.0.4355 기준 확인) 데스크톱 YouTube Studio에서 직접 설정해야 합니다.

- 최종 화면(End screen) 및 카드(Card)
- 업로드된 동영상의 미디어 파일 교체(`videos.update`는 미디어를 받지 않음)
- 다국어 더빙 오디오 트랙
- 언어별 썸네일
- 언어별 태그
