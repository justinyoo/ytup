# 스크립트와 자동화

`--no-input`, `--yes`, 범위 지정 `--dry-run`, 기계 판독 가능한 `--json`, 예측 가능한 종료 코드를 조합해 셸 스크립트, CI 파이프라인, 코딩 에이전트에서 `ytup`을 안정적으로 자동화할 수 있습니다.

## 비대화형 실행

기계 판독 가능한 상태 조회 및 드라이 런 미리보기:

```bash
ytup auth status --json
ytup validate video.json --json
```

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --dry-run --no-input --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --dry-run --no-input --json
```

비대화형 실제 실행:

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --no-input --yes --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --no-input --yes --json
```

- `--no-input`은 모든 프롬프트를 비활성화하며 브라우저를 절대 열지 않습니다. 필수 값이 누락되었거나 로그인이 필요하면 종료 코드 `2` 또는 `3`으로 종료합니다.
- 대화형 터미널이 없거나 `--json`을 전달한 경우, `--yes`(`upload`, `update`, `playlist create`/`update`/`add`/`remove`/`move`) 또는 `--force`(다른 클라이언트 ID 교체 시 `auth init`, `auth remove`)를 명시적으로 전달하지 않으면 파괴적 작업이나 실제 YouTube 쓰기 실행을 거부합니다.
- **`--no-input`을 지원하는 명령어**: `auth init`, `auth remove`, `upload`, `update` 및 모든 `playlist` 하위 명령어(`list`, `show`, `create`, `update`, `add`, `remove`, `move`). 그 외 명령어는 `--json`을 전달하거나 TTY 없이 실행할 때 비대화형으로 동작합니다(단, `auth login`은 로그인이 필요할 때 사용자 OAuth 동의를 위해 브라우저를 엽니다).

## 범위 지정 `--dry-run`

`--dry-run`은 파일, 로컬 상태 또는 YouTube 변경 내용을 미리 보여 주는 상태 변경 명령어에서만 지원합니다.

- **지원**: `upload`, `update`, `playlist create`, `playlist update`, `playlist add`, `playlist remove`, `playlist move`, `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`.
- **미지원**: 읽기 전용 명령어(`auth status`, `auth list`, `defaults show`, `playlist list`, `playlist show`, `validate`, `schema`), `auth login`(대화형 OAuth 흐름), `auth switch`(단일 활성 프로필 포인터 전환).

드라이 런의 네트워크 및 쓰기 보장 사항은 다음과 같습니다.

- `upload --dry-run`, `playlist create --dry-run` 및 로컬 `auth`/`defaults --dry-run` 명령어는 **로그인 없이** 실행되며 외부 서비스에 연결하거나 `~/.ytup`에 아무것도 기록하지 않습니다.
- `update --dry-run`과 `playlist update`/`add`/`remove`/`move --dry-run`은 읽기 권한(`youtube.readonly`, `update`에서 동영상 자막을 검사할 때는 `youtube.force-ssl` 추가)을 사용해 현재 YouTube 값을 조회하고 쓰기 작업 없이 변경 전후 비교(Diff)를 계산합니다.

## 기계 판독 가능한 `--json`

원시 JSON Schema를 출력하는 `schema`를 제외한 모든 명령어가 `--json`을 지원합니다.

- 들여쓰기된 단일 UTF-8 JSON 객체를 **표준 출력**(stdout)으로 기록하며, Spectre 표, ANSI 마크업, 프롬프트, 진행률 표시줄을 stdout에 출력하지 않습니다.
- 모든 응답에는 `command`(예: `"upload"`, `"update"`, `"auth status"`)와 `ok`(`true` 또는 `false`)가 포함되며, `--dry-run`을 지원하는 명령어에는 `dryRun`도 포함됩니다.
- 값이 `null`인 선택 속성은 생략됩니다. 토큰 값, 리프레시 토큰, 클라이언트 보안 비밀번호는 절대 직렬화되지 않습니다.
- 파싱 오류, 유효성 검사 오류, 런타임 실패 시에도 정확한 프로세스 종료 코드를 유지하면서 보안 정보가 마스킹된 구조화 오류 엔벨로프를 출력합니다.

### 예시: `ytup validate --json`

```json
{
  "command": "validate",
  "ok": true,
  "file": "/path/to/video.json",
  "issues": []
}
```

### 예시: `ytup upload --dry-run --no-input --json`

```json
{
  "command": "upload",
  "ok": true,
  "dryRun": true,
  "profile": "default",
  "alreadyUploaded": false,
  "restart": false,
  "resuming": false,
  "privacy": "unlisted",
  "visibility": "Unlisted",
  "video": {
    "path": "/path/to/demo.mp4",
    "bytes": 10485760
  },
  "metadata": {
    "title": "Building AI apps with .NET",
    "descriptionCharacters": 240,
    "descriptionLines": 8,
    "tags": ["dotnet", "ai"],
    "combinedTagLength": 9,
    "tagsMaxCombinedCharacters": 500,
    "categoryId": "28",
    "category": "28 (Science & Technology)",
    "language": "en",
    "localizations": [],
    "captions": [],
    "privacy": "unlisted",
    "visibility": "Unlisted"
  },
  "steps": [
    {
      "kind": "upload",
      "title": "Upload the video as private",
      "apiCalls": "videos.insert",
      "quotaUnits": 0,
      "scope": "youtube.upload",
      "resumes": false
    },
    {
      "kind": "publish",
      "title": "Publish as unlisted",
      "apiCalls": "videos.list, videos.update",
      "quotaUnits": 51,
      "scope": "youtube.force-ssl"
    }
  ],
  "quota": {
    "units": 51,
    "dailyLimit": 10000,
    "videoInsertCalls": 1,
    "videoInsertDailyLimit": 100
  },
  "authorization": {
    "signedIn": true,
    "requiredScopes": ["youtube.force-ssl", "youtube.upload"],
    "grantedScopes": ["email", "openid", "youtube.force-ssl"],
    "missingScopes": []
  }
}
```

### 예시: 구조화된 오류 응답

`--json`을 지정한 명령어가 실패하면 stdout에 마스킹된 오류 엔벨로프(`ok: false`)가 출력되고 해당하는 [종료 코드](../reference/commands.md#종료-코드)로 프로세스가 종료됩니다.

```json
{
  "command": "upload",
  "ok": false,
  "exitCode": 2,
  "error": "Title must be at most 100 characters.",
  "hint": "Run 'ytup --help' for usage.",
  "issues": [
    {
      "severity": "error",
      "field": "title",
      "message": "Title must be at most 100 characters."
    }
  ]
}
```

런타임 업로드나 수정 실패 시에는 `videoId`와 `step`도 함께 채워질 수 있으므로, 스크립트에서 부분 업로드된 비공개 동영상을 기록하고 나중에 재개를 예약할 수 있습니다.

## 종료 코드

| 종료 코드 | 의미 | 일반적인 스크립트 대응 |
| --- | --- | --- |
| `0` | 성공(`--dry-run`, "이미 업로드됨", "변경할 항목 없음" 포함) | 다음 단계 진행 |
| `1` | 업로드, 수정 또는 API 호출 실패, 또는 확인 프롬프트 거절 | `error`/`step`/`videoId` 확인 후 원인 해결 및 재실행하여 재개 |
| `2` | 잘못된 메타데이터나 옵션, 필수 값 누락, 또는 `--yes`/`--force` 누락 | `issues` 수정 또는 명시적 확인 플래그 추가 |
| `3` | 로그인이 필요하거나 실패함(테스트 상태 7일 토큰 만료 포함) | `ytup auth login`으로 재인증 |
| `130` | Ctrl+C / SIGTERM으로 취소됨 | 나중에 안전하게 다시 실행해 재개 |

## 환경 변수

- `YTUP_HOME`: 기본 `~/.ytup` 대신 사용할 절대 경로(격리된 CI 워크스페이스나 테스트에 유용).
- `YTUP_PROFILE`: 현재 셸에서 활성 프로필을 재정의합니다.
- `YTUP_CLIENT_SECRET`: OAuth `client_secret.json` 파일 경로를 재정의합니다.

AI 코딩 에이전트 연동 방법은 [AI 에이전트와 함께 쓰기](ai-agent-skills.md)를 참고하십시오.
