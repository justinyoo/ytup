# 프로필과 업로드 기본값

이름이 지정된 프로필로 여러 Google 계정과 YouTube 채널(브랜드 계정 채널 포함)을 관리하고, 프로필별로 재사용 가능한 채널 수준의 업로드 기본값을 저장할 수 있습니다.

## 프로필과 다중 계정

**프로필**(Profile)은 하나의 Google 계정과 하나의 YouTube 채널을 나타내는 이름 붙은 로그인 구성입니다. 기존 단일 계정 로그인은 별도의 마이그레이션 없이 `default` 프로필로 자동 인식됩니다.

### 이름 규칙

프로필 이름은 **대소문자를 구분하지 않고 일치**시키면서 **입력한 대소문자를 그대로 표시**하는 **kebab-case** 규칙을 따릅니다.

- 허용 문자: ASCII 영문자(`a`–`z`, `A`–`Z`), 숫자(`0`–`9`), 단일 하이픈(`-`), 최대 64자.
- 숫자로 시작할 수 있습니다(예: `2nd-channel`, `work`, `matdaAIga`, `team-2026`).
- 일치 비교 시 대소문자를 무시하지만(`--profile matdaaiga`로 `matdaAIga` 조회 가능), 표시할 때는 사용자가 입력한 원래 대소문자를 유지합니다(`default`는 항상 소문자).
- `default`는 첫 프로필에 제안되는 기본 이름일 뿐이며(프로필 도입 이전 로그인에서도 자동 감지됨), 다른 프로필과 마찬가지로 삭제할 수 있습니다.
- 앞뒤 하이픈(`-work`, `work-`), 연속 하이픈(`work--2`), 공백, 경로 구분자, 64자 초과 이름, OS 예약 장치 이름(`con`, `nul`, `com1` 등)은 거부됩니다.

### 프로필 선택 및 전환

프로필은 다음 우선순위에 따라 결정됩니다.

1. 명령줄의 `--profile <name>`
2. `YTUP_PROFILE` 환경 변수
3. `ytup auth switch --profile <name>`으로 저장된 활성 프로필(최초 `ytup auth login` 시 자동 설정되거나, 레거시 로그인이 있으면 `default`)

대화형 `ytup auth login` 동작 방식은 다음과 같습니다.

- **최초 로그인(등록된 프로필 없음)**: 프로필 이름(기본값: `default`)을 묻고 해당 프로필을 활성 프로필로 지정합니다.
- **활성 프로필이 만료되었거나 로그아웃된 경우**: 해당 활성 프로필로 바로 다시 로그인합니다.
- **활성 프로필이 이미 로그인된 경우**(`--profile`이나 `--force` 미지정): 취소, 새 프로필 추가(`default`, `default-1`, … 제안) 또는 재로그인 중 선택하도록 안내합니다. `--profile`을 함께 지정하면 재로그인 전에 `[y/N] (N)` 확인을 요청합니다.
- **비활성 프로필로 로그인하는 경우**: `--switch`를 전달하면 즉시 활성 프로필로 전환합니다. 생략하면 대화형 터미널에서 `Switch active profile to '<name>'? [y/N] (N)`을 묻습니다.

프로필 로그인, 전환, 조회 명령어는 다음과 같습니다.

```bash
# 최초 로그인: 프로필 이름(기본값: 'default')을 묻고
# 활성 프로필로 지정
ytup auth login

# 두 번째 계정 또는 브랜드 계정 채널 로그인
# (--switch를 추가하면 즉시 활성화)
ytup auth login --profile work --switch

# 나중에 활성 프로필 전환(이미 존재하는 프로필이어야 함)
ytup auth switch --profile work

# 전체 프로필, 활성 프로필 또는 특정 프로필 조회
ytup auth list
ytup auth status
ytup auth status --profile work
```

활성 프로필을 전환하지 않고 다른 프로필로 일회성 업로드나 수정을 실행할 수도 있습니다.

```bash
ytup upload \
  --profile work \
  --video demo.mp4 \
  --title "Work demo"
```

프로필을 로그아웃하거나 영구 삭제하려면 다음 명령어를 사용합니다.

```bash
# 특정 프로필 또는 로그인된 모든 프로필 로그아웃
# (업로드 기본값과 OAuth 클라이언트 파일은 유지)
ytup auth logout --profile work
ytup auth logout --all

# 프로필 영구 삭제(토큰, 기본값, 저장된 진행 상태,
# 프로필별 OAuth 클라이언트 모두 제거)
ytup auth remove --profile work
```

업로드 진행 상태는 프로필마다 격리되므로, 같은 동영상 파일을 여러 채널에 업로드하더라도 두 번째 채널에서 "Nothing to do"가 보고되지 않습니다. 특정 프로필에 별도의 Google Cloud 프로젝트와 할당량을 할당하려면 [선택적 프로필별 OAuth 클라이언트](../getting-started/google-cloud-setup.md#선택적-프로필별-oauth-클라이언트)를 참고하십시오.

## 프로필 업로드 기본값

프로필마다 재사용 가능한 채널 수준의 기본값을 저장해 두면, 프로필을 전환할 때 해당 채널의 표준 설정이 자동으로 따라옵니다.

`work` 프로필의 기본값을 구성하는 예시는 다음과 같습니다.

```bash
ytup defaults set --profile work \
  --category "Science & Technology" \
  --language ko \
  --tags dotnet ai \
  --playlist "PL..." \
  --privacy unlisted \
  --made-for-kids false \
  --description-file ./channel-footer.md
```

기본값을 미리 보거나 조회하거나 초기화하려면 다음과 같이 실행합니다.

```bash
# 저장 전에 변경 사항 미리보기
ytup defaults set --profile work --privacy public --dry-run

# 활성 프로필 또는 지정한 프로필의 기본값 조회
# ('show'는 생략 가능)
ytup defaults
ytup defaults show --profile work

# 개별 필드 또는 모든 기본값 초기화
ytup defaults clear --profile work --description --tags
ytup defaults clear --profile work --all
```

### 지원하는 기본값 필드

`--description`(`-d`), `--description-file`(절대 경로로 저장), `--tags`, `--category`, `--language`, `--playlist`, `--privacy`(`private`, `unlisted`, `public`), `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`를 지원합니다.

동영상별 고유 필드(`--video`, `--title`, `--localized-title`, `--localized-description`, `--localized-description-file`, `--thumbnail`, `--caption`, `--publish-at`)는 의도적으로 제외되어 있습니다.

### 기본값 동작 방식

- `defaults set`은 기존 기본값과 점진적으로 병합하며 저장 전에 모든 필드의 유효성을 검사합니다. `--description`을 설정하면 저장된 `--description-file`을 대체하며, 그 반대도 마찬가지입니다.
- `ytup upload` 실행 중에는 CLI 옵션, `--meta` JSON 값, 대화형 프롬프트가 필드 단위(`description`, `tags` 포함)로 프로필 기본값보다 우선합니다. 자세한 내용은 [값 병합 우선순위](../reference/metadata-schema.md#값-병합-우선순위)를 참고하십시오.
- 대화형 안내 모드(`ytup upload`)에서는 다음과 같이 동작합니다.
  - 설명 편집기 열기를 거절하면 기본 설명을 유지하고, 편집기를 열면 기본 설명이나 설명 파일 내용이 수정 가능한 템플릿으로 미리 채워집니다.
  - 태그를 비워 두면 기본 태그를 유지합니다.
  - 공개 상태 선택 목록에서 기본 공개 상태가 첫 번째로 표시됩니다.
- 프로필 업로드 기본값은 **`ytup upload`에만** 적용되며 `ytup update`에는 절대 적용되지 않습니다.
- 기본값은 `ytup auth logout` 및 `ytup auth logout --all`을 실행해도 보존되며, `ytup defaults clear` 또는 `ytup auth remove`를 실행할 때만 제거됩니다.
