# Google Cloud 설정

`ytup`은 사용자가 직접 생성한 Google OAuth 클라이언트를 통해 YouTube 채널의 동영상을 업로드하고 수정합니다. 이 설정은 최초 한 번만 수행하면 되며 몇 분 안에 완료할 수 있습니다.

*Google Cloud 콘솔 단계 마지막 확인일: 2026년 12월 14일*

## OAuth 클라이언트 생성

1. [Google Cloud 콘솔](https://console.cloud.google.com/)에서 새 프로젝트를 생성하거나 기존 프로젝트를 선택합니다. 결제를 활성화할 필요는 없습니다.
2. [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com) 페이지를 열고 상단에서 해당 프로젝트가 선택되어 있는지 확인한 뒤 **사용**(Enable)을 선택합니다.
3. OAuth 동의 화면인 [Google Auth Platform](https://console.cloud.google.com/auth/overview)을 열고 **시작하기**(Get started)를 선택한 뒤 앱을 생성합니다.
   - **앱 정보**(App information): `ytup` 같은 앱 이름과 사용자 지원 이메일 주소
   - **대상**(Audience): **외부**(External)
   - **연락처 정보**(Contact information): 본인 이메일 주소

   Google API 서비스 사용자 데이터 정책에 동의한 뒤 **만들기**(Create)를 선택합니다. **데이터 액세스**(Data access) 페이지에서 권한 범위(Scope)를 미리 추가할 필요는 없습니다. `ytup`은 로그인할 때 필요한 권한만 요청합니다.
4. [대상(Audience)](https://console.cloud.google.com/auth/audience) 페이지에서 게시 상태를 **테스트**(Testing)로 유지하고 **앱 게시**(Publish app)를 선택하지 마십시오. **테스트 사용자**(Test users) 아래에서 **사용자 추가**(Add users)를 선택하고 채널을 소유한 Google 계정(및 프로필로 사용할 다른 Google 계정)을 추가합니다.
5. [클라이언트(Clients)](https://console.cloud.google.com/auth/clients) 페이지에서 **클라이언트 만들기**(Create client)를 선택하고 애플리케이션 유형으로 **데스크톱 앱**(Desktop app)을 고른 뒤 이름을 입력하고 **만들기**(Create)를 선택합니다.

   **열리는 대화상자에서 JSON 다운로드(Download JSON)를 선택하십시오.** Google은 클라이언트 보안 비밀번호를 생성 시점에 한 번만 표시하므로 나중에 파일을 다시 다운로드할 수 없습니다. 대화상자를 먼저 닫았다면 해당 클라이언트를 삭제하고 새로 생성해야 합니다.

> **참고:** 상태를 **테스트**(Testing)로 유지하면 등록된 테스트 사용자만 로그인할 수 있으며, 민감한 YouTube 권한 범위(`youtube.upload`, `youtube.readonly`, `youtube.force-ssl`)에 대한 Google OAuth 검사를 거치지 않아도 됩니다. 테스트 상태의 외부(External) 앱에서는 Google이 **7일** 후 리프레시 토큰(Refresh token)을 만료시키므로, 안내 메시지가 나오면 `ytup auth login`을 다시 실행하십시오. 7일 만료를 피하려면 **내부**(Internal) 대상을 사용하거나(Google Workspace 계정 전용), 검사 없이 **앱 게시**(Publish app)를 선택할 수 있습니다(사용자 100명 미만). 게시하면 7일마다 리프레시 토큰이 만료되지 않지만, 클라이언트 파일을 가진 모든 Google 계정이 로그인을 시도할 수 있으며 미인증 앱 경고는 그대로 표시됩니다.

## 클라이언트 보안 비밀번호 파일 설치

다운로드한 JSON 파일을 `ytup auth init`으로 설치합니다.

```bash
ytup auth init
```

`ytup`은 다운로드 폴더에서 가장 최근의 `client_secret*.json` 파일을 찾아 설치 여부를 확인합니다. 파일이 **데스크톱 앱** 클라이언트용인지 검증한 뒤 `~/.ytup/client_secret.json`(Windows에서는 `%USERPROFILE%/.ytup/client_secret.json`)에 저장하고 원본 다운로드 파일을 삭제합니다. macOS와 Linux에서는 본인만 파일과 폴더를 읽을 수 있도록 권한을 제한합니다(`0600` 및 `0700`).

- **특정 파일 설치**: `ytup auth init path/to/client_secret.json` 형태로 경로를 전달합니다. 원본 파일을 남기려면 `--keep`을, 변경 사항을 미리 보려면 `--dry-run`을 추가합니다.
- **수동으로 복사한 파일의 권한 수정**: 파일 인수 없이 `ytup auth init`을 실행합니다. 다른 사용자가 파일을 읽을 수 있는 상태이면 `ytup auth status`가 경고를 표시합니다.
- **사용자 지정 경로**: 클라이언트 파일을 다른 위치에 두려면 `--client-secret <path>`를 전달하거나 `YTUP_CLIENT_SECRET`을 설정하십시오. 설정 폴더 전체를 이동하려면 `YTUP_HOME`을 절대 경로로 설정합니다.
- **기존 클라이언트 교체**: 다른 클라이언트 ID를 설치할 때는 확인을 요청하며(`--force`로 생략 가능), 새 클라이언트로 갱신할 수 없는 기존 로컬 로그인 정보를 삭제합니다. 같은 클라이언트 ID의 보안 비밀번호만 교체(로테이션)하는 경우에는 기존 로그인 정보가 유지됩니다.

## 로그인

로그인한 뒤 연결된 Google 계정과 YouTube 채널을 확인합니다.

```bash
ytup auth login
ytup auth status
```

- `--profile` 없이 처음 로그인하면 `ytup`이 프로필 이름(기본값: `default`)을 묻고 해당 프로필을 활성 프로필로 지정합니다.
- 브라우저에 Google 로그인 화면이 열립니다(자동으로 열리지 않으면 `ytup`이 직접 열 수 있도록 URL을 출력합니다). Google이 앱을 확인하지 않았다는 경고를 표시하지만, 테스트 상태의 개인 앱에서는 정상적인 동작이므로 **계속**(Continue)을 선택하십시오.
- Google 계정이 브랜드 계정(Brand Account) 등 여러 채널을 관리하는 경우 Google이 권한을 부여할 채널을 묻습니다. 이 프로필에 연결할 채널을 선택하십시오.
- 기본적으로 `ytup`은 `openid`, `email`과 함께 `youtube.force-ssl`(*YouTube 동영상, 평가, 댓글, 자막 보기, 수정 및 영구 삭제*)을 요청합니다. 이 권한 하나로 업로드, `ytup update`, 썸네일, 채널 정보 표시, 자막, 재생목록, 게시 및 예약 공개를 모두 처리할 수 있습니다.
- 권한을 비공개 업로드와 썸네일(및 자막 조회를 제외한 읽기 전용 `update --dry-run`)로 제한하려면 `ytup auth login --upload-only`를 실행하십시오. 이 옵션은 `youtube.upload`, `youtube.readonly`, `openid`, `email`을 요청합니다. 동의 화면의 체크박스는 모두 선택한 상태로 두십시오.
- `ytup auth status`로 설정을 확인합니다. **OAuth client**에 `Desktop app client`, **Signed in**에 `yes`가 표시되고 **Account**와 **Channel**에 로그인한 계정과 채널이 나타나면 정상입니다.

## 다중 계정 및 채널

기본적으로 하나의 Google Cloud 프로젝트와 공유 `~/.ytup/client_secret.json`만으로 모든 프로필을 사용할 수 있습니다.

1. [대상(Audience)](https://console.cloud.google.com/auth/audience) 페이지에서 추가할 각 Google 계정을 **테스트 사용자**(Test users)에 등록합니다(추가 채널이 이미 등록한 Google 계정 산하의 브랜드 계정이라면 이 단계를 건너뛰십시오).
2. kebab-case 형식의 프로필 이름으로 로그인하고 Google 동의 화면에서 해당 프로필의 채널을 선택합니다.

   ```bash
   ytup auth login --profile work --switch
   ytup auth list
   ```

프로필 이름 규칙, 프로필 전환, 프로필별 업로드 기본값은 [프로필과 업로드 기본값](../guides/profiles-and-defaults.md)을 참고하십시오.

### 선택적 프로필별 OAuth 클라이언트

YouTube Data API 할당량은 Google Cloud 프로젝트 단위로 적용됩니다(기본적으로 하루 10,000단위 및 하루 100회의 `videos.insert` 호출). 특정 프로필에 별도의 Google Cloud 프로젝트나 할당량이 필요하다면 해당 프로젝트의 데스크톱 앱 OAuth JSON을 다운로드해 그 프로필에만 설치할 수 있습니다.

```bash
ytup auth init path/to/work_client_secret.json --profile work
ytup auth login --profile work
```

`ytup`은 해당 파일을 `~/.ytup/profiles/work/client_secret.json`(macOS 및 Linux에서 `0600`)에 저장하고 `work` 프로필에만 사용합니다. 나머지 프로필은 계속 공유 `~/.ytup/client_secret.json`을 사용합니다. 공유 클라이언트를 교체하면 공유 클라이언트를 사용하는 프로필의 로컬 로그인만 삭제되며, 프로필 전용 클라이언트를 교체하면 해당 프로필의 로컬 로그인만 삭제됩니다.

## 다른 컴퓨터에서 ytup 사용하기

다른 컴퓨터에는 `client_secret.json`(및 필요한 프로필별 `profiles/<name>/client_secret.json`) 파일만 복사한 뒤 `ytup auth init <file>`(또는 `--profile <name>`)로 설치하고 `ytup auth login`을 실행하십시오. `tokens` 폴더는 복사하지 마십시오. 컴퓨터마다 별도로 로그인해야 하며, Windows에서는 토큰을 생성한 컴퓨터의 해당 사용자 계정에서만 복호화할 수 있습니다.

## 문제 해결

<details>
<summary>로그인 중 액세스 차단됨(계정이 테스트 사용자가 아님)</summary>

외부 앱이 **테스트**(Testing) 상태인 동안에는 등록된 테스트 사용자만 로그인할 수 있습니다. [대상(Audience)](https://console.cloud.google.com/auth/audience) 페이지를 열어 채널을 소유한 Google 계정을 **테스트 사용자**(Test users)에 추가한 뒤 `ytup auth login`을 다시 실행하십시오.

</details>

<details>
<summary>7일 후 로그인 만료(<code>invalid_grant</code>)</summary>

외부 앱이 **테스트**(Testing) 상태인 동안에는 Google이 7일 후 리프레시 토큰을 만료시킵니다. `ytup auth login`(필요에 따라 `--profile <name>` 또는 `--upload-only` 포함)을 실행하여 다시 로그인하십시오.

</details>

<details>
<summary>"Google에서 확인하지 않은 앱(Google hasn't verified this app)" 경고</summary>

**테스트**(Testing) 상태의 개인 OAuth 앱에서는 정상적으로 표시되는 경고입니다. **계속**(Continue)을 선택해 로그인을 진행하십시오.

</details>

<details>
<summary>로그인 후 권한 누락 오류</summary>

Google 동의 화면에서는 개별 권한의 체크를 해제할 수 있습니다. `ytup`이 권한이 부여되지 않았다고 보고하면 다시 로그인(`ytup auth login`)하고 요청된 체크박스를 모두 선택한 상태로 진행하십시오.

</details>

<details>
<summary>웹 애플리케이션(Web application) 클라이언트 거부됨</summary>

`ytup`은 **데스크톱 앱**(Desktop app) 클라이언트를 요구하며 **웹 애플리케이션**(Web application) 파일은 거부합니다. [클라이언트(Clients)](https://console.cloud.google.com/auth/clients) 페이지에서 **데스크톱 앱** 클라이언트를 생성한 뒤 해당 JSON 파일을 `ytup auth init <file>`로 설치하십시오.

</details>

<details>
<summary>JSON 다운로드를 클릭하기 전에 클라이언트 대화상자를 닫음</summary>

Google은 클라이언트 보안 비밀번호를 한 번만 표시합니다. [클라이언트(Clients)](https://console.cloud.google.com/auth/clients) 페이지에서 해당 클라이언트를 삭제하고 새 **데스크톱 앱** 클라이언트를 만든 뒤 열리는 대화상자에서 **JSON 다운로드**(Download JSON)를 선택하십시오.

</details>

<details>
<summary>다른 사용자가 <code>client_secret.json</code>을 읽을 수 있다는 경고(macOS 및 Linux)</summary>

파일 인수 없이 `ytup auth init`(프로필별 클라이언트의 경우 `ytup auth init --profile <name>`)을 실행해 설치된 파일과 폴더의 권한을 수정하십시오. `--client-secret`이나 `YTUP_CLIENT_SECRET`으로 다른 위치에 보관 중이라면 `chmod 600 <path>`를 실행하십시오.

</details>

<details>
<summary><code>ytup auth switch</code> 후에도 잘못된 프로필이 사용됨</summary>

셸에 설정된 `YTUP_PROFILE` 환경 변수는 `config.json`에 저장된 활성 프로필보다 우선합니다. `ytup auth list` 또는 `ytup auth status`로 환경 변수 재정의가 활성화되어 있는지 확인한 뒤 `YTUP_PROFILE`을 해제하거나 업데이트하십시오.

</details>

<details>
<summary>설치한 <code>client_secret.json</code>이 무시됨</summary>

셸에 설정된 `YTUP_CLIENT_SECRET` 환경 변수는 프로필별 클라이언트 파일과 공유 클라이언트 파일보다 모두 우선합니다. `ytup auth status`로 실제 적용된 경로를 확인하고, 설치된 파일을 사용하려면 `YTUP_CLIENT_SECRET`을 해제하십시오.

</details>

## 액세스 취소

단일 프로필 로그아웃부터 로컬 `ytup` 상태 전체 초기화까지 필요한 정리 수준을 선택할 수 있습니다.

| 범위 | 명령어 또는 작업 | 제거되는 항목 | 유지되는 항목 |
| --- | --- | --- | --- |
| 활성 또는 지정 프로필 | `ytup auth logout [--profile <name>]` | Google OAuth 부여 권한 + 프로필 토큰 | 업로드 기본값, 진행 상태, OAuth 클라이언트 |
| 로그인된 모든 프로필 | `ytup auth logout --all` | Google 부여 권한 + 모든 프로필 토큰 | 업로드 기본값, 진행 상태, OAuth 클라이언트 |
| 프로필 영구 삭제 | `ytup auth remove --profile <name>` | 부여 권한, 토큰, 기본값, 진행 상태, 프로필별 클라이언트 | 다른 프로필, 공유 OAuth 클라이언트 |
| Google 계정에서 취소 | [myaccount.google.com/connections](https://myaccount.google.com/connections) | Google 측 앱 인증 | 로컬 `~/.ytup` 파일 |
| 로컬 전체 초기화 | `~/.ytup`(Windows에서는 `%USERPROFILE%/.ytup`) 삭제 | 모든 로컬 토큰, 프로필, 기본값, 클라이언트 파일 | 업로드된 YouTube 동영상 |

```bash
# 활성 프로필 로그아웃(또는 지정한 프로필 로그아웃)
ytup auth logout
ytup auth logout --profile work

# 로그인된 모든 프로필 한 번에 로그아웃
ytup auth logout --all

# 프로필과 로컬 폴더 영구 삭제
ytup auth remove --profile work
```

`logout`이나 `remove` 명령어에 `--dry-run`을 추가하면 아무것도 변경하지 않고 결과를 미리 볼 수 있으며, `--no-revoke`를 전달하면 Google에 요청하지 않고 로컬 파일만 삭제합니다.

> **주의:** `~/.ytup`(Windows에서는 `%USERPROFILE%/.ytup`)을 삭제하면 모든 로컬 토큰, 프로필, 업로드 기본값, 저장된 재개 진행 상태, 설치된 `client_secret.json` 파일이 영구적으로 제거됩니다. 로컬 토큰을 먼저 삭제한 상태에서 Google 측 OAuth 권한도 취소하려면 [myaccount.google.com/connections](https://myaccount.google.com/connections)에서 앱을 제거하십시오.
