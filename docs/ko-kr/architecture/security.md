# 보안 설계

OAuth PKCE와 `state` 검증, 최소 권한(Least privilege) 범위, 보호된 토큰 및 상태 저장소, 보안 정보 마스킹, `InputFileGuard`를 아우르는 `ytup`의 보안 아키텍처를 설명합니다.

이 설계는 `porjo/youtubeuploader`나 `eat-pray-ai/yutu` 같은 유사 YouTube 업로드 CLI 검토에서 발견된 보안 문제를 직접 해결하도록 구축했습니다.

## OAuth

- **PKCE 및 오프라인 갱신**: `Google.Apis.Auth`의 `PkceGoogleAuthorizationCodeFlow`에 PKCE(`S256`), `access_type=offline`, `prompt=consent`(리프레시 토큰을 확실히 발급받기 위함), 점진적 인증을 위한 `include_granted_scopes=true`를 조합해 사용합니다.
- **루프백 전용 리디렉션**: 리터럴 리디렉션 URI `http://127.0.0.1:<port>/authorize/`에 바인딩합니다(`CallbackUriChooserStrategy.ForceLoopbackIp`를 적용한 `LocalServerCodeReceiver`). Windows에서는 `HttpListener`(`http.sys`)가 `127.0.0.1`에서만 수신 대기하며 LAN 연결을 거부함을 검증했고, macOS와 Linux에서는 관리형 리스너가 리터럴 루프백 주소에 바인딩합니다.
- **명시적 `state` 검증**: `Google.Apis.Auth`의 설치형 앱 흐름은 `state`를 설정하거나 검증하지 않습니다. `ytup`은 코드 수신기를 래핑하여 `RandomNumberGenerator`로 암호학적으로 안전한 256비트 난수 `state`를 생성하고, 콜백의 `state`가 일치하지 않으면 상수 시간(Constant-time) 비교로 거부합니다.
- **대기 시간 제한 및 취소**: 브라우저 로그인은 기본적으로 5분간 대기하며(`--timeout`으로 10~3,600초 설정 가능) Ctrl+C 취소를 지원합니다.
- **데스크톱 앱 클라이언트 강제**: Google **데스크톱 앱**(Desktop app) OAuth 클라이언트 JSON만 허용하며 **웹 애플리케이션**(Web application) 클라이언트 파일은 거부합니다.
- **수동 브라우저 폴백**: 자동 브라우저 실행이 불가능한 환경을 위해 인증 URL(보안 비밀번호 미포함)을 터미널에 출력해 사용자가 직접 열 수 있도록 지원합니다.

## 최소 권한

- **기본 로그인(`ytup auth login`)**: `https://www.googleapis.com/auth/youtube.force-ssl`과 OIDC 계정 식별 권한 범위(`openid`, `https://www.googleapis.com/auth/userinfo.email`)를 요청합니다. 이 단일 YouTube 권한 범위로 업로드, `ytup update` 수정, 썸네일 설정, 채널 식별 조회(`channels.list`, 1단위), 자막 및 재생목록 관리, 게시 및 예약 공개를 모두 수행하므로 불필요한 `youtube.readonly` 체크박스를 줄일 수 있습니다. 계정 이메일은 추가 네트워크 호출 없이 `id_token`에서 로컬로 파싱합니다.
- **선택적 최소 범위(`ytup auth login --upload-only`)**: `https://www.googleapis.com/auth/youtube.upload`와 읽기 전용 계정·채널 식별 권한(`https://www.googleapis.com/auth/youtube.readonly`, `openid`, `email`)만 요청합니다. 비공개 업로드, 맞춤 썸네일, 자막 조회를 제외한 `update --dry-run`에 충분합니다.
- **단계별 권한 범위 추적**: `upload`와 `update`는 각 단계에 필요한 정확한 권한 범위(읽기는 `youtube.readonly`, `videos.insert`와 `thumbnails.set`은 `youtube.upload`, `videos.update`·자막·재생목록은 `youtube.force-ssl`)를 추적하며, `youtube.force-ssl`이 `youtube.upload`와 `youtube.readonly`를 모두 충족하는 것으로 처리합니다. 좁은 범위의 `--upload-only` 토큰과 기존 `youtube.upload` 토큰은 비공개 업로드에서 계속 동작하며, 더 넓은 권한이 필요한 단계에 도달할 때만 점진적으로 상향을 요청합니다.
- **광범위 권한 미요청**: `ytup`은 `youtube`나 `youtubepartner` 권한을 절대 요청하지 않습니다.
- **동의 체크박스 검증**: Google 동의 화면에서는 사용자가 개별 권한의 체크를 해제할 수 있으므로, `ytup`은 로그인 후 실제 부여된 권한 범위를 검증하여 필수 권한이 누락되면 명확한 오류로 실패합니다(선택적 식별 권한은 경고와 함께 안전하게 축소 동작함).
- **비대화형 안전성**: `--no-input` 모드나 TTY가 없는 환경에서는 브라우저를 절대 열지 않으며 종료 코드 `3`으로 실패합니다.

## 토큰 및 상태 저장소

- **단일 크로스 플랫폼 설정 폴더**: 문서와 스크립트의 일관성을 위해 OS마다 다른 `%APPDATA%`/`XDG_CONFIG_HOME` 경로 대신 모든 데이터를 `~/.ytup`(Windows에서는 `%USERPROFILE%/.ytup`, macOS·Linux에서는 `$HOME/.ytup`) 아래에 보관합니다. 절대 경로 `YTUP_HOME`으로 위치를 변경할 수 있습니다.
- **보호된 토큰**: 정규화된 프로필 이름을 키로 사용하는 사용자 지정 `IDataStore`를 통해 `tokens/` 아래에 저장합니다(프로필 도입 이전 로그인은 마이그레이션 없이 `default`로 인식). Windows에서는 DPAPI(`CurrentUser`, `AppName` 기반 엔트로피)로 암호화하고, macOS와 Linux에서는 `0700` 디렉터리 안에 `0600` 권한으로 원자적(임시 파일 작성 후 이름 변경)으로 기록합니다. 현재 작업 디렉터리에는 아무것도 쓰지 않으며 Google의 기본 `FileDataStore`는 사용하지 않습니다.
- **프로필 구성 및 기본값**: `~/.ytup/config.json`(활성 프로필)과 `~/.ytup/profiles/<name>/profile.json`(캐시된 계정·채널 정보 및 업로드 기본값)은 Unix 계열에서 `0700` 디렉터리 내 `0600` 권한으로 원자적으로 기록합니다. 읽기 작업은 파일이나 디렉터리를 절대 생성하지 않습니다.
- **OAuth 클라이언트 파일(`client_secret.json`)**:
  - 공유 기본 경로: `~/.ytup/client_secret.json`, 선택적 프로필별 재정의 경로: `~/.ytup/profiles/<name>/client_secret.json`.
  - 해석 우선순위: `--client-secret` > `YTUP_CLIENT_SECRET` > 프로필별 파일 > 공유 파일.
  - `ytup auth init`은 다운로드한 JSON을 한 번만 읽고(최대 64 KB 제한) 데스크톱 앱 클라이언트인지 검증한 뒤 바이트를 원자적으로 기록(`0600` 임시 파일 + 이름 변경)하고, `--keep`이 없으면 원본 다운로드 파일을 삭제합니다. 파일 인수가 없으면 다운로드 폴더(Windows Downloads 알려진 폴더, `XDG_DOWNLOAD_DIR` 또는 `~/Downloads`)에서 가장 최근의 `client_secret*.json`을 제안합니다.
  - 클라이언트 파일은 일반 JSON 형식을 유지합니다(Google 라이브러리 요구 사항이며 데스크톱 앱 클라이언트 보안 비밀번호는 기밀로 취급되지 않음). Windows에서는 사용자 프로필 ACL에 의존하며, macOS와 Linux에서는 `auth init`이 파일, 프로필 디렉터리, `~/.ytup`에서 그룹·기타 사용자 권한을 제거합니다. 사용자 지정 `YTUP_HOME`의 경우 공유 디렉터리의 권한이 의도치 않게 변경되지 않도록 `ytup` 자체 항목(`client_secret.json`, `config.json`, `profiles`, `tokens`, `state`, `.DS_Store`)만 들어 있을 때만 디렉터리 권한을 강화하고 그렇지 않으면 경고를 출력합니다.
  - 설치된 클라이언트를 다른 클라이언트 ID로 교체하려면 확인이나 `--force`가 필요하며, 해당 클라이언트에 연결된 로컬 로그인만 삭제합니다(독립된 프로필별 클라이언트를 쓰는 프로필의 토큰은 유지). 같은 클라이언트 ID의 보안 비밀번호만 갱신하면 기존 로그인을 보존합니다.
  - `ytup auth status`는 해석된 클라이언트 보안 비밀번호 파일이나 설치 디렉터리를 그룹 또는 다른 사용자가 읽을 수 있을 때 경고를 표시합니다.
- **이동 가능한 폴더**: DPAPI 엔트로피는 `AppName`에서 파생되고 파일 이름에 폴더 경로가 포함되지 않으므로, 같은 컴퓨터의 같은 사용자 계정이라면 `YTUP_HOME`으로 `~/.ytup`을 옮겨도 로그인 정보와 저장된 진행 상태를 계속 읽을 수 있습니다.

## 출력에서 보안 정보 제외

- 토큰, 인가 코드, 클라이언트 보안 비밀번호는 `--verbose`를 활성화하더라도 절대 출력, 로깅하거나 `--json` 출력에 직렬화하지 않습니다.
- 디버그 수준의 인가 코드 로깅과 오류 수준의 재개 가능한 업로드 세션 URI 덤프를 방지하기 위해 Google 클라이언트 라이브러리의 로거는 기본 `NullLogger`로 유지합니다. HTTP 요청·응답 본문도 절대 덤프하지 않습니다.
- `client_secret.json`이나 토큰 저장소의 파싱 오류는 비밀 값이 포함될 수 있는 파서 세부 내용을 노출하지 않고 일반 오류 메시지를 반환합니다.
- 터미널 텍스트와 `--json` 오류 엔벨로프를 포함한 모든 오류 출력은 심층 방어(Defense in depth) 수단으로 `SecretRedactor`를 거치며, 액세스 토큰·리프레시 토큰·인가 코드·클라이언트 보안 비밀번호 형태의 값을 마스킹합니다.

## 입력 파일

사용자가 제공한 모든 파일 입력(동영상, 썸네일, 자막, 설명 파일, 메타데이터 JSON)은 `InputFileGuard`를 통해 열립니다.

- **확장자 허용 목록**: 차단 목록이 아닌 유형별 허용 목록을 사용자 지정 경로와 해석된 최종 경로 양쪽 모두에서 검사합니다.
- **열린 핸들 식별 검증**: 파일을 연 뒤 `InputFileGuard`는 **실제로 열린 파일**의 정체를 확인합니다. Windows에서는 `GetFinalPathNameByHandleW`와 볼륨 일련번호 및 128비트 파일 ID(`FileIdInfo`를 사용한 `GetFileInformationByHandleEx`, ReFS 및 Dev Drive 지원), Linux에서는 `/proc/self/fd`, macOS 및 기타 Unix 시스템에서는 심볼릭 링크 해석을 사용합니다.
- **설정 폴더 제외**: 활성 `client_secret.json`이나 `~/.ytup` 내부 파일(`config.json`, `profiles/`, `tokens/`, `state/`)로 해석되는 모든 파일은 거부합니다. 열린 핸들을 기준으로 검사하므로 끝점 마침표·공백, Windows 8.3 단축 이름(`YOUTUB~1.JSO`), 심볼릭 링크, 디렉터리 정션, (Windows의) 하드 링크를 이용한 우회를 모두 차단합니다.
- **TOCTOU 완화 및 매직 바이트 검사**: 업로드는 검증 시 열어 둔 동일한 핸들(읽기 공유 전용)에서 읽으며, 썸네일은 유효한 JPEG 또는 PNG 시그니처를 갖춰야 하고, 유효성 검사 이후 동영상 크기나 마지막 수정 시각이 변경되면 업로드 단계가 즉시 중단됩니다.
