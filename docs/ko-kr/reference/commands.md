# 명령어 및 옵션

모든 `ytup` 명령어, 옵션, 환경 변수, 종료 코드에 대한 전체 CLI 레퍼런스입니다.

## 명령어

각 명령어를 선택하면 전용 옵션과 동작 방식을 확인할 수 있습니다. 여러 명령어에서 공유하는 플래그(`--json`, `--dry-run`, `--no-input`, `--profile`, `--client-secret`)는 [공통 옵션](#공통-옵션)에 정리되어 있습니다.

| 명령어 | 요약 |
| --- | --- |
| [`ytup auth init`](#ytup-auth-init) | 데스크톱 앱 OAuth `client_secret.json`을 소유자 전용 권한으로 설치합니다. |
| [`ytup auth login`](#ytup-auth-login) | 브라우저에서 특정 프로필의 Google 로그인을 수행합니다. |
| [`ytup auth switch`](#ytup-auth-switch) | 활성 프로필을 전환합니다. |
| [`ytup auth list`](#ytup-auth-list) | 프로필 목록, 활성 표시(`*`), 계정, 채널, 업로드 기본값을 표시합니다. |
| [`ytup auth status`](#ytup-auth-status) | 프로필의 OAuth 클라이언트, 권한, 로그인 상태, 업로드 기본값을 조회합니다. |
| [`ytup auth logout`](#ytup-auth-logout) | 업로드 기본값과 클라이언트 파일은 유지한 채 Google 액세스를 취소하고 로컬 토큰을 삭제합니다. |
| [`ytup auth remove`](#ytup-auth-remove) | 프로필의 인증을 취소하고 로컬 폴더를 영구 삭제합니다. |
| [`ytup defaults [show]`](#ytup-defaults-show) | 프로필에 구성된 업로드 기본값을 표시합니다. |
| [`ytup defaults set`](#ytup-defaults-set) | 검증된 프로필별 업로드 기본값을 설정하거나 병합합니다. |
| [`ytup defaults clear`](#ytup-defaults-clear) | 프로필의 전체 또는 선택한 업로드 기본값을 초기화합니다. |
| [`ytup upload`](#upload-명령어) | 유효성을 검사하고 자동 재개 기능으로 비공개 업로드한 뒤 썸네일·자막·재생목록을 첨부하여 게시하거나 예약 공개합니다. |
| [`ytup update`](#update-명령어) | 현재 YouTube 값을 읽어 변경 전후 비교(Diff)를 미리 본 뒤 업로드된 동영상을 수정합니다. |
| [`ytup playlist list`](#ytup-playlist-list) | 로그인된 채널이 소유한 재생목록을 조회합니다. |
| [`ytup playlist show`](#ytup-playlist-show) | 재생목록의 메타데이터, 다국어 현지화 및 선택적으로 동영상 항목을 표시합니다. |
| [`ytup playlist create`](#ytup-playlist-create) | 제목, 설명, 공개 상태, 언어, 다국어 현지화를 지정해 새 재생목록을 생성합니다. |
| [`ytup playlist update`](#ytup-playlist-update) | 현재 재생목록 값을 읽어 변경 전후 비교를 미리 본 뒤 재생목록 메타데이터나 다국어 현지화를 수정합니다. |
| [`ytup playlist add`](#ytup-playlist-add) | 하나 이상의 동영상을 재생목록에 추가합니다(선택적 1부터 시작하는 위치 지정 가능). |
| [`ytup playlist remove`](#ytup-playlist-remove) | 동영상 ID 또는 재생목록 항목 ID로 재생목록에서 하나 이상의 동영상을 제거합니다. |
| [`ytup playlist move`](#ytup-playlist-move) | 수동 정렬된 재생목록에서 동영상을 새로운 1부터 시작하는 위치로 이동합니다. |
| [`ytup validate`](#validate-명령어) | 동영상 또는 재생목록 JSON 메타데이터 파일을 해당 스키마와 YouTube 제한 사항에 맞춰 로컬에서 검사합니다. |
| [`ytup schema`](#schema-명령어) | 동영상 또는 재생목록 메타데이터 파일용 JSON Schema를 출력하거나 파일로 저장합니다. |

## 공통 옵션

| 옵션 | 적용 대상 | 설명 |
| --- | --- | --- |
| `--help`, `-h`, `-?` | 모든 명령어 | 명령어 사용법을 출력하고 종료합니다. |
| `--verbose` | 모든 명령어 | 상세 진단 로그를 출력합니다(토큰과 보안 비밀번호는 계속 마스킹됨). |
| `--version` | 루트(`ytup`) | 설치된 CLI 버전을 출력합니다(`ytup --version`). |
| `--json` | `schema` 제외 전체 | 기계 판독 가능한 JSON 출력을 stdout으로 기록합니다. [스크립트와 자동화](../guides/automation.md#기계-판독-가능한---json)를 참고하십시오. |
| `--dry-run` | 상태 변경 명령어 | `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`, `upload`, `update` 및 `playlist create`/`update`/`add`/`remove`/`move`에서 실제로 기록하지 않고 변경 사항을 미리 봅니다. |
| `--no-input` | `auth init`, `auth remove`, `upload`, `update`, `playlist *` | 프롬프트를 표시하거나 브라우저를 열지 않습니다. 필수 값이나 확인 플래그가 누락되면 종료 코드 `2` 또는 `3`으로 종료합니다. |
| `--profile <name>` | 프로필 지원 명령어 | `auth`(`list` 제외), `defaults`, `upload`, `update`, `playlist`의 대상 프로필(kebab-case)을 지정합니다. `auth switch`와 `auth remove`에서는 필수입니다. [`YTUP_PROFILE`](#환경-변수)보다 우선합니다. |
| `--client-secret <path>` | OAuth 및 `validate` | `auth login`/`status`/`logout`/`remove`, `upload`, `update`, `playlist`, `validate`에서 사용할 데스크톱 앱 `client_secret.json` 경로입니다. [`YTUP_CLIENT_SECRET`](#환경-변수)보다 우선합니다(`auth init`은 위치 인수를 사용함). |

## `auth` 명령어

데스크톱 앱 OAuth 클라이언트 파일, Google 로그인, 이름 지정 프로필을 관리합니다.

### `ytup auth init`

사용법: `ytup auth init [file]`

다운로드한 OAuth 클라이언트 파일을 본인만 읽을 수 있는 권한으로 `~/.ytup/client_secret.json`(`--profile` 지정 시 `~/.ytup/profiles/<name>/client_secret.json`)에 설치하고 원본 다운로드 파일을 삭제합니다. `[file]`을 생략하면 다운로드 폴더에서 가장 최근의 `client_secret*.json`을 제안하거나 이미 설치된 클라이언트 파일의 권한을 수정합니다.

| 옵션 | 설명 |
| --- | --- |
| `[file]` | 다운로드한 데스크톱 앱 OAuth JSON 파일의 선택적 경로입니다. |
| `--keep` | 설치 후 원본 다운로드 파일을 삭제하지 않고 유지합니다. |
| `--force` | 확인을 묻지 않고 다른 클라이언트 ID로 교체합니다(영향을 받는 로컬 로그인은 삭제됨). |

**공통 옵션**: `--profile`, `--no-input`, `--dry-run`, `--json`([공통 옵션](#공통-옵션) 참고).

### `ytup auth login`

사용법: `ytup auth login`

브라우저에서 프로필의 Google 로그인을 수행합니다. 기본적으로 `youtube.force-ssl`, `openid`, `email` 권한 범위(Scope)를 요청합니다. 최초 로그인 시 프로필 이름(기본값: `default`)을 묻습니다.

| 옵션 | 설명 |
| --- | --- |
| `--switch` | 로그인 직후 해당 프로필을 활성 프로필로 전환합니다. |
| `--upload-only` | 최소 권한 `youtube.upload` + `youtube.readonly`만 요청합니다(비공개 업로드, 썸네일, 자막 조회 없는 읽기 전용 `update --dry-run`용). |
| `--force` | 프로필이 이미 로그인된 상태여도 확인 프롬프트 없이 다시 로그인합니다. |
| `--timeout <seconds>` | 기본 5분 브라우저 로그인 제한 시간을 변경합니다(`10`~`3,600`초). |

**공통 옵션**: `--profile`, `--json`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup auth switch`

사용법: `ytup auth switch --profile <name>`

이미 존재하는 프로필을 활성 프로필로 지정합니다.

**공통 옵션**: `--profile`(필수), `--json`([공통 옵션](#공통-옵션) 참고).

### `ytup auth list`

사용법: `ytup auth list`

기존 프로필 목록을 표시하고 활성 프로필을 `*`로 표시하며 로그인 상태, Google 계정, YouTube 채널, OAuth 클라이언트 출처, 구성된 업로드 기본값을 보여 줍니다.

- **공통 옵션**: `--json`([공통 옵션](#공통-옵션) 참고).

### `ytup auth status`

사용법: `ytup auth status`

활성(또는 지정한) 프로필의 클라이언트 보안 비밀번호 파일, 권한 경고, 로그인 상태, Google 계정, YouTube 채널, 부여된 권한 범위, 업로드 기본값 요약을 표시합니다. 토큰 값은 절대 표시되지 않습니다.

- **공통 옵션**: `--profile`, `--json`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup auth logout`

사용법: `ytup auth logout`

단일 프로필 또는 `--all` 지정 시 로그인된 모든 프로필의 Google 액세스 권한을 취소하고 로컬 토큰을 삭제합니다. 업로드 기본값과 OAuth 클라이언트 파일은 유지합니다.

| 옵션 | 설명 |
| --- | --- |
| `--all` | 로그인된 모든 프로필을 한 번에 로그아웃합니다(`--profile`과 함께 사용 불가). |
| `--no-revoke` | Google 측 권한 취소 요청 없이 로컬 토큰만 삭제합니다. |

**공통 옵션**: `--profile`, `--dry-run`, `--json`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup auth remove`

사용법: `ytup auth remove --profile <name>`

`default`를 포함한 임의의 프로필을 영구 삭제합니다. 토큰을 취소·삭제하고 해당 프로필의 로컬 폴더(업로드 기본값, 저장된 진행 상태, 프로필별 OAuth 클라이언트)를 제거합니다. 삭제한 프로필이 활성 프로필이었다면 남은 첫 번째 프로필로 전환하거나 활성 선택을 해제합니다.

| 옵션 | 설명 |
| --- | --- |
| `--profile <name>` | 필수. 삭제할 프로필 이름입니다. |
| `--force` | 확인 프롬프트를 건너뜁니다. |
| `--no-revoke` | Google 측 권한 취소 요청 없이 로컬 파일만 삭제합니다. |

**공통 옵션**: `--no-input`, `--dry-run`, `--json`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

## `defaults` 명령어

재사용 가능한 프로필별 업로드 기본값을 관리합니다(`ytup upload`에만 적용되며 `ytup update`에는 적용되지 않음).

### `ytup defaults show`

사용법: `ytup defaults [show]`

활성 프로필 또는 지정한 프로필에 구성된 업로드 기본값을 표시합니다(`show`는 생략 가능).

- **공통 옵션**: `--profile`, `--json`([공통 옵션](#공통-옵션) 참고).

### `ytup defaults set`

사용법: `ytup defaults set [default options]`

프로필의 업로드 기본값을 설정하거나 기존 값에 병합합니다(저장 전 유효성 검사 수행). 생략한 필드는 기존 값을 유지하며, `--description`을 지정하면 저장된 `--description-file`을 대체하고 그 반대도 동일합니다.

- **허용 필드 옵션**: `--description`(`-d`), `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`(값 규칙은 [`upload` 명령어](#upload-명령어)와 동일).
- **공통 옵션**: `--profile`, `--dry-run`, `--json`([공통 옵션](#공통-옵션) 참고).

### `ytup defaults clear`

사용법: `ytup defaults clear [--all | <field flags>]`

프로필의 전체 또는 선택한 업로드 기본값을 초기화합니다.

| 옵션 | 설명 |
| --- | --- |
| `--all` | 해당 프로필에 저장된 모든 업로드 기본값을 초기화합니다. |
| `<field flags>` | 초기화할 하나 이상의 필드 플래그: `--description`, `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`. |

**공통 옵션**: `--profile`, `--dry-run`, `--json`([공통 옵션](#공통-옵션) 참고).

## `upload` 명령어

사용법: `ytup upload [options]`

입력값의 유효성을 검사하고 요약(프로필, 계정, 채널, 단계, 할당량)을 표시한 뒤, 단계별 자동 재개 기능으로 비공개 업로드하고 썸네일·자막·재생목록을 첨부한 다음 게시하거나 예약 공개합니다.

모든 입력을 명시적으로 유지하고 `--tags`나 `--caption`에 전달한 값이 동영상 경로로 잘못 해석되지 않도록 `--video`(`-v`)는 위치 인수가 아닌 이름 지정 옵션으로 제공합니다. 대응하는 `--meta` JSON 필드는 [JSON 메타데이터와 스키마](metadata-schema.md#스키마-필드)를 참고하십시오.

| 옵션 | 설명 |
| --- | --- |
| `--video`, `-v` `<file>` | 명령줄에서는 선택 사항이며 JSON 파일이나 프롬프트로 제공할 수 있습니다. |
| `--meta`, `-m` `<file>` | JSON 메타데이터 파일입니다. 파일 안의 상대 경로는 해당 JSON 파일의 폴더를 기준으로 해석됩니다. |
| `--title`, `-t` | 1~100자, `<` 및 `>` 사용 불가. |
| `--description`, `-d` | 최대 5,000자, `<` 및 `>` 사용 불가. |
| `--description-file` `<file>` | 설명을 담은 텍스트(`.txt`, `.md`) 파일(최대 64 KB). |
| `--tags` `<tags>` | 쉼표 또는 공백으로 구분하며 반복 지정 가능합니다. 메타데이터 파일의 태그를 대체합니다. |
| `--category` | 숫자 카테고리 ID(`"28"`) 또는 잘 알려진 카테고리 이름(`"Science & Technology"`). |
| `--language` | BCP-47 언어 코드(예: `ko`, `en-US`). `snippet.defaultLanguage`와 `snippet.defaultAudioLanguage`를 모두 설정합니다. `localizations`를 지정하면 필수입니다. |
| `--localized-title` `<lang>=<title>` | 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. 1~100자, `<` 및 `>` 불가. `--meta`와 언어별로 병합됩니다. |
| `--localized-description` `<lang>=<text>` | 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. 1~5,000자, `<` 및 `>` 불가. `--meta`와 언어별로 병합되며 같은 언어에 `--localized-description-file`과 함께 지정할 수 없습니다. |
| `--localized-description-file` `<lang>=<file>` | 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. 다국어 설명을 담은 텍스트(`.txt`, `.md`) 파일입니다. `--meta`와 언어별로 병합되며 같은 언어에 `--localized-description`과 함께 지정할 수 없습니다. |
| `--thumbnail` `<file>` | `.jpg`, `.jpeg` 또는 `.png`, 최대 50 MB(Movies 카테고리 동영상은 2 MB). 인증된 채널이 필요합니다. |
| `--caption` `<lang>=<file>` | 공백으로 구분된 여러 값(`en=en.srt ko=ko.vtt`) 또는 반복 플래그를 허용합니다. 같은 언어의 메타데이터 파일 자막 트랙을 대체합니다. |
| `--playlist` | 재생목록 ID 또는 `list=` 쿼리가 포함된 재생목록 URL. |
| `--privacy` | `private`(기본값), `unlisted` 또는 `public`. 업로드는 마지막 단계 전까지 항상 비공개로 진행됩니다. |
| `--publish-at` `<datetime>` | ISO 8601 날짜 및 시간(예: `2028-01-15T09:00:00+09:00`, 오프셋 생략 시 로컬 시간). 공개(public) 예약 게시를 설정합니다. |
| `--made-for-kids` `<bool>` | `true` 또는 `false`. 지정하지 않으면 전송하지 않습니다. |
| `--synthetic-media` `<bool>` | AI 생성·변형 콘텐츠 공개 여부(`true` 또는 `false`). 지정하지 않으면 전송하지 않습니다. |
| `--embeddable` `<bool>` | `true` 또는 `false`. 지정하지 않으면 전송하지 않습니다. |
| `--public-stats-viewable` `<bool>` | `true` 또는 `false`. 지정하지 않으면 전송하지 않습니다. |
| `--license` | `youtube` 또는 `creativeCommon`. 지정하지 않으면 전송하지 않습니다. |
| `--yes`, `-y` | 확인 프롬프트를 건너뜁니다. |
| `--restart` | 선택한 프로필에서 이 동영상 파일에 저장된 진행 상태를 삭제하고 새 업로드를 시작합니다. |

**공통 옵션**: `--no-input`, `--dry-run`(로그인이나 업로드 없이 유효성을 검사하고 계획을 출력), `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

## `update` 명령어

사용법: `ytup update [options]`

YouTube에서 현재 값을 읽어 변경 전후 비교(Diff)와 예상 할당량을 표시한 뒤, 업로드된 동영상의 메타데이터, 다국어 현지화, 썸네일, 자막, 재생목록 또는 공개 상태를 수정합니다. 대응하는 `--meta` JSON 필드는 [JSON 메타데이터와 스키마](metadata-schema.md#스키마-필드)를 참고하십시오.

| 옵션 | 설명 |
| --- | --- |
| `--video-id` `<id-or-url>` | 11자리 순수 YouTube 동영상 ID 또는 URL(`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/`, Studio URL). |
| `--video`, `-v` `<file>` | 선택한 프로필에서 이전에 `ytup`으로 업로드한 로컬 동영상 파일. 저장된 진행 상태에서 동영상 ID를 찾습니다. |
| `--meta`, `-m` `<file>` | JSON 메타데이터 파일입니다. 상대 경로는 해당 JSON 파일의 폴더를 기준으로 해석되며, CLI 옵션이 파일 값보다 우선합니다. |
| `--title`, `-t` | 새 제목: 1~100자, `<` 및 `>` 사용 불가. |
| `--description`, `-d` | 새 설명: 최대 5,000자, `<` 및 `>` 사용 불가. |
| `--description-file` `<file>` | `.txt` 또는 `.md` 파일에서 새 설명을 읽어 옵니다. |
| `--clear-description` | 기존 설명을 비웁니다. |
| `--tags` `<tags>` | 태그를 교체합니다(쉼표 또는 공백 구분, 반복 지정 가능). |
| `--clear-tags` | 기존 태그를 모두 비웁니다. |
| `--category` | 숫자 카테고리 ID 또는 잘 알려진 카테고리 이름. |
| `--language` | 기본 BCP-47 언어 코드(`snippet.defaultLanguage` 및 `snippet.defaultAudioLanguage`). |
| `--localized-title` `<lang>=<title>` | 언어별 다국어 제목을 병합합니다(반복 지정 가능). |
| `--localized-description` `<lang>=<text>` | 언어별 다국어 설명을 병합합니다(반복 지정 가능). |
| `--localized-description-file` `<lang>=<file>` | `.txt` 또는 `.md` 파일에서 다국어 설명을 읽어 옵니다(반복 지정 가능). |
| `--remove-localization` `<lang>` | BCP-47 언어 코드로 다국어 현지화 항목을 제거합니다(반복 지정 가능). |
| `--thumbnail` `<file>` | 새 맞춤 썸네일을 업로드합니다(`.jpg`, `.jpeg` 또는 `.png`, 최대 50 MB, Movies 카테고리는 2 MB). 인증된 채널이 필요합니다. |
| `--force-thumbnail` | 저장된 지문과 일치하더라도 `--meta`의 썸네일을 강제로 다시 업로드합니다. |
| `--caption` `<lang>=<file>` | 자막 트랙을 추가하거나 해당 언어의 기존 비자동(Non-ASR) 트랙을 교체합니다(교체 시 최대 20 MiB, 반복 지정 가능). |
| `--playlist` `<playlist>` | 동영상을 하나 이상의 재생목록에 추가합니다(ID 또는 URL, 반복 지정 가능, 이미 속해 있으면 건너뜀). |
| `--remove-playlist` `<playlist>` | 하나 이상의 재생목록에서 동영상을 제거합니다(ID 또는 URL, 반복 지정 가능). |
| `--privacy` | `private`, `unlisted` 또는 `public`. `--publish-at`을 함께 지정하지 않으면 기존 예약 공개를 취소합니다. |
| `--publish-at` `<datetime>` | 미래 시점의 공개(public) 예약 게시를 설정합니다(ISO 8601, 오프셋 생략 시 로컬 시간). |
| `--made-for-kids` `<bool>` | 아동용 동영상 여부를 선언합니다(`true` 또는 `false`). |
| `--synthetic-media` `<bool>` | 사실적인 변형 또는 합성(AI 생성) 콘텐츠 여부를 공개합니다(`true` 또는 `false`). |
| `--embeddable` `<bool>` | 다른 사이트의 동영상 퍼가기 허용 여부(`true` 또는 `false`). |
| `--public-stats-viewable` `<bool>` | 확장 통계의 공개 표시 여부(`true` 또는 `false`). |
| `--license` | `youtube` 또는 `creativeCommon`. |
| `--yes`, `-y` | 확인 프롬프트를 건너뜁니다(`--no-input`이나 `--json`으로 실제 쓰기를 적용할 때 필수). |

**공통 옵션**: `--no-input`, `--dry-run`(읽기 권한으로 로그인해 쓰기 없이 변경 전후 비교만 출력), `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

## `playlist` 명령어

YouTube 재생목록을 조회, 확인, 생성, 수정하고 동영상 항목을 관리합니다. 재생목록 삭제(`playlists.delete`)는 의도적으로 제외되어 있습니다.

### `ytup playlist list`

사용법: `ytup playlist list [options]`

로그인된 채널이 소유한 재생목록을 조회합니다(`playlists.list`, `youtube.readonly`, 50개 페이지당 할당량 1단위).

| 옵션 | 설명 |
| --- | --- |
| `--privacy` | 공개 상태로 재생목록 필터링: `private`, `unlisted` 또는 `public`. |
| `--limit` `<count>` | 반환할 최대 재생목록 수(`1` 이상). |

**공통 옵션**: `--no-input`, `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup playlist show`

사용법: `ytup playlist show [options]`

재생목록의 메타데이터, 다국어 현지화 및 선택적으로 동영상 항목을 표시합니다(`playlists.list`, 1단위, `youtube.readonly`).

| 옵션 | 설명 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 재생목록 ID, `youtube.com/playlist?list=<id>` 또는 `studio.youtube.com/playlist/<id>/videos`. 생략하면 대화형으로 입력받습니다. |
| `--items` | 재생목록의 동영상 항목을 포함합니다(`playlistItems.list`, 50개 페이지당 1단위, 1부터 시작하는 위치와 항목 ID 포함). |
| `--limit` `<count>` | 가져올 최대 항목 수(`1` 이상, `--items` 필수). |

**공통 옵션**: `--no-input`, `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup playlist create`

사용법: `ytup playlist create [options]`

새 재생목록을 생성합니다(`playlists.insert`, 할당량 50단위, `youtube.force-ssl`).

| 옵션 | 설명 |
| --- | --- |
| `--meta`, `-m` `<file>` | JSON 재생목록 메타데이터 파일(`ytup-playlist.schema.json`). 파일 안의 상대 경로는 해당 JSON 파일의 폴더를 기준으로 해석되며, CLI 옵션이 파일 값보다 우선합니다. |
| `--title`, `-t` | 필수(또는 `--meta`/프롬프트로 제공). 1~150자, `<`, `>`, `U+2028` 사용 불가. |
| `--description`, `-d` | 최대 5,000자, `<` 및 `>` 사용 불가. |
| `--description-file` `<file>` | `.txt` 또는 `.md` 파일에서 설명을 읽어 옵니다(최대 64 KB). |
| `--privacy` | `private`(기본값), `unlisted` 또는 `public`. |
| `--language` | 기본 BCP-47 언어 코드(`snippet.defaultLanguage`). 다국어 현지화를 지정하면 필수입니다. |
| `--localized-title` `<lang>=<title>` | 다국어 제목(1~150자). 공백으로 구분된 여러 값 또는 반복 플래그를 허용하며 `--meta`와 언어별로 병합됩니다. |
| `--localized-description` `<lang>=<text>` | 선택적 다국어 설명(최대 5,000자). 공백으로 구분된 여러 값 또는 반복 플래그를 허용하며 `--meta`와 언어별로 병합됩니다. |
| `--localized-description-file` `<lang>=<file>` | `.txt` 또는 `.md` 파일에서 다국어 설명을 읽어 옵니다. 공백으로 구분된 여러 값 또는 반복 플래그를 허용하며 `--meta`와 언어별로 병합됩니다. |
| `--yes`, `-y` | 확인 프롬프트를 건너뜁니다(`--no-input`이나 `--json`으로 실제 쓰기를 적용할 때 필수). |

**공통 옵션**: `--no-input`, `--dry-run`(로그인이나 쓰기 없이 로컬에서 유효성을 검사하고 계획을 출력), `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup playlist update`

사용법: `ytup playlist update [options]`

YouTube에서 현재 값을 읽어(`playlists.list`, 1단위, `youtube.readonly`) 변경 전후 비교를 미리 보고, 변경하지 않은 `description`, `defaultLanguage`, `localizations`를 보존한 채 재생목록을 수정합니다(`playlists.update`, 50단위, `youtube.force-ssl`).

| 옵션 | 설명 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 재생목록 ID 또는 URL. 생략하면 대화형으로 입력받습니다. |
| `--meta`, `-m` `<file>` | JSON 재생목록 메타데이터 파일(`ytup-playlist.schema.json`). 상대 경로는 해당 JSON 파일의 폴더를 기준으로 해석됩니다. CLI 옵션이 파일 값보다 우선하며, `"description": ""` 또는 `"language": ""`로 해당 필드를 비울 수 있습니다. |
| `--title`, `-t` | 새 제목: 1~150자, `<`, `>`, `U+2028` 사용 불가. |
| `--description`, `-d` | 새 설명: 최대 5,000자, `<` 및 `>` 사용 불가. |
| `--description-file` `<file>` | `.txt` 또는 `.md` 파일에서 새 설명을 읽어 옵니다. |
| `--clear-description` | 기존 설명을 비웁니다. |
| `--privacy` | `private`, `unlisted` 또는 `public`. |
| `--language` | 기본 BCP-47 언어 코드(`snippet.defaultLanguage`). |
| `--clear-language` | 기본 언어를 비웁니다(남은 다국어 현지화가 없을 때만 허용). |
| `--localized-title` `<lang>=<title>` | 언어별 다국어 제목을 병합합니다. 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. |
| `--localized-description` `<lang>=<text>` | 언어별 다국어 설명을 병합합니다. 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. |
| `--localized-description-file` `<lang>=<file>` | `.txt` 또는 `.md` 파일에서 다국어 설명을 읽어 옵니다. 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. |
| `--remove-localization` `<lang>` | BCP-47 언어 코드로 다국어 현지화 항목을 제거합니다. 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. |
| `--yes`, `-y` | 확인 프롬프트를 건너뜁니다(`--no-input`이나 `--json`으로 실제 쓰기를 적용할 때 필수). |

**공통 옵션**: `--no-input`, `--dry-run`(`youtube.readonly`로 조회해 쓰기 없이 변경 전후 비교만 출력), `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup playlist add`

사용법: `ytup playlist add [options]`

재생목록을 조회한 뒤(`playlists.list` 및 `playlistItems.list`, `youtube.readonly`) 하나 이상의 동영상을 추가합니다(`playlistItems.insert`, 추가된 동영상당 50단위, `youtube.force-ssl`).

| 옵션 | 설명 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 대상 재생목록 ID 또는 URL. 생략하면 대화형으로 입력받습니다. |
| `--video-id` `<id-or-url>` | 하나 이상의 YouTube 동영상 ID 또는 URL. 공백으로 구분된 여러 값 또는 반복 플래그를 허용하며, `--allow-duplicates`를 지정하지 않으면 이미 재생목록에 있는 동영상은 건너뜁니다. |
| `--position` `<number>` | 1부터 시작하는 선택적 대상 위치(`1` = 첫 번째 동영상). YouTube Studio에서 수동(Manual) 정렬이 설정되어 있어야 합니다. 여러 동영상은 `<number>`부터 순차적으로 삽입됩니다. |
| `--allow-duplicates` | 이미 재생목록에 있는 동영상도 중복 삽입합니다. |
| `--yes`, `-y` | 확인 프롬프트를 건너뜁니다(`--no-input`이나 `--json`으로 실제 쓰기를 적용할 때 필수). |

**공통 옵션**: `--no-input`, `--dry-run`(`youtube.readonly`로 조회해 쓰기 없이 추가 내용을 미리 표시), `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup playlist remove`

사용법: `ytup playlist remove [options]`

재생목록을 조회한 뒤(`playlists.list` 및 `playlistItems.list`, `youtube.readonly`) 하나 이상의 동영상을 분리합니다(`playlistItems.delete`, 항목당 50단위, `youtube.force-ssl`). 동영상이나 재생목록 자체는 삭제하지 않습니다.

| 옵션 | 설명 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 대상 재생목록 ID 또는 URL. 생략하면 대화형으로 입력받습니다. |
| `--video-id` `<id-or-url>` | 재생목록에서 제거할 하나 이상의 동영상 ID 또는 URL. 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. |
| `--item-id` `<item-id>` | 제거할 특정 재생목록 항목 ID(`playlist show --items`에서 확인). 공백으로 구분된 여러 값 또는 반복 플래그를 허용합니다. |
| `--yes`, `-y` | 확인 프롬프트를 건너뜁니다(`--no-input`이나 `--json`으로 실제 쓰기를 적용할 때 필수). |

**공통 옵션**: `--no-input`, `--dry-run`(`youtube.readonly`로 조회해 쓰기 없이 제거 내용을 미리 표시), `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

### `ytup playlist move`

사용법: `ytup playlist move [options]`

재생목록 항목을 조회한 뒤(`playlists.list` 및 `playlistItems.list`, `youtube.readonly`) 수동 정렬된 재생목록에서 동영상 하나를 새로운 1부터 시작하는 위치로 이동합니다(`playlistItems.update`, `part=snippet`, 50단위, `youtube.force-ssl`).

| 옵션 | 설명 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 대상 재생목록 ID 또는 URL. 생략하면 대화형으로 입력받습니다. |
| `--video-id` `<id-or-url>` | 이동할 동영상 ID 또는 URL. `--item-id`와 함께 지정할 수 없습니다. |
| `--item-id` `<item-id>` | 이동할 특정 재생목록 항목 ID(`playlist show --items`에서 확인). 같은 동영상이 재생목록에 여러 번 포함되어 있을 때 필수입니다. |
| `--position` `<number>` | 1부터 시작하는 대상 위치(`1` = 첫 번째 동영상). YouTube Studio에서 수동 정렬이 설정되어 있어야 합니다. |
| `--yes`, `-y` | 확인 프롬프트를 건너뜁니다(`--no-input`이나 `--json`으로 실제 쓰기를 적용할 때 필수). |

**공통 옵션**: `--no-input`, `--dry-run`(`youtube.readonly`로 조회해 쓰기 없이 위치 변경 내용을 미리 표시), `--json`, `--profile`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

## `validate` 명령어

사용법: `ytup validate [--playlist] <meta.json>`

로그인하거나 YouTube를 호출하지 않고 로컬에서 동영상 또는 재생목록 메타데이터 파일을 해당 스키마와 YouTube 제한 사항에 맞춰 검사합니다.

| 인수 / 옵션 | 설명 |
| --- | --- |
| `<meta.json>` | 유효성을 검사할 JSON 메타데이터 파일의 필수 경로입니다. |
| `--playlist` | 동영상 메타데이터 대신 재생목록 스키마(`ytup-playlist.schema.json`)와 재생목록 제한 사항에 맞춰 유효성을 검사합니다. |

**공통 옵션**: `--json`, `--client-secret`([공통 옵션](#공통-옵션) 참고).

## `schema` 명령어

사용법: `ytup schema [--playlist] [--output <file>]`

동영상 또는 재생목록 메타데이터 파일용 JSON Schema를 stdout으로 출력하거나 파일에 기록합니다.

| 옵션 | 설명 |
| --- | --- |
| `--playlist` | 동영상 메타데이터 스키마 대신 재생목록 메타데이터 스키마(`ytup-playlist.schema.json`)를 출력합니다. |
| `--output`, `-o` `<file>` | 생성된 스키마를 stdout 대신 `<file>`에 기록합니다. |

**공통 옵션**: `--help`, `--verbose`(`--json`과 `--dry-run`은 지원하지 않음, [공통 옵션](#공통-옵션) 참고).

## 환경 변수

| 변수 | CLI 재정의 옵션 | 용도 |
| --- | --- | --- |
| `YTUP_HOME` | — | 기본 `~/.ytup`(Windows에서는 `%USERPROFILE%/.ytup`) 설정 폴더 대신 사용할 절대 경로입니다. |
| `YTUP_PROFILE` | [`--profile`](#공통-옵션) | `config.json`에 저장된 활성 프로필을 재정의합니다. |
| `YTUP_CLIENT_SECRET` | [`--client-secret`](#공통-옵션) | 프로필별 및 공유 `client_secret.json` 파일을 재정의합니다. |

## 종료 코드

| 종료 코드 | 의미 |
| --- | --- |
| `0` | 성공(`--dry-run`, "이미 업로드됨", "변경할 항목 없음" 포함). |
| `1` | 업로드, 수정 또는 API 호출이 실패했거나 확인 프롬프트를 거절했습니다. |
| `2` | 메타데이터나 옵션이 잘못되었거나, 필수 값이 누락되었거나, 비대화형 모드에서 `--yes`/`--force`가 누락되었습니다. |
| `3` | 로그인이 필요하거나 로그인에 실패했습니다. |
| `130` | Ctrl+C / SIGTERM으로 취소되었습니다. |

## 옵션 정렬 순서

`--help`는 알파벳 순이 아니라 작업 흐름 순서에 따라 명령어와 옵션을 나열합니다([clig.dev](https://clig.dev/#help) 및 `dotnet` 관례 준수, System.CommandLine은 선언 순서를 유지함).

1. 위치 인수(별도 섹션에 표시).
2. 주요 옵션 — 메타데이터 파일 순서(대상/메타, 상세 정보, 다국어 현지화, 첨부 파일, 공개 상태).
3. 대부분의 실행에서 비워 두는 세부 옵션(`--made-for-kids` 같은 상태 선언).
4. 실행 제어(`--no-input`, `--yes`, `--dry-run`, `--restart`, `--force`, `--json`).
5. 설정 재정의(`--profile`, `--client-secret`).
6. 자동 추가되는 공통 옵션(`--help`, `-h`, `-?`, 루트의 `--version`, `--verbose`).

최상위 명령어는 사용 순서인 `auth`, `defaults`, `upload`, `update`, `playlist`, 그리고 보조 도구인 `validate`, `schema` 순으로 나열됩니다.
