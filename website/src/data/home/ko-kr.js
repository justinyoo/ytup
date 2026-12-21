// @ts-check

/**
 * `website/src/content/docs/ko-kr/index.mdx`에서 사용하는 한국어 랜딩 페이지 문구입니다.
 * 각 로캘은 `.github/localization-state/<locale>.json`에서 독립적으로 SHA-256 기준선을
 * 추적할 수 있도록 `website/src/data/home/<locale>.js`에 별도로 배치합니다.
 *
 * 인라인 백틱 코드(예: `` `--dry-run` ``)는 `HomePage.astro`가 원시 HTML 삽입이나
 * SmartyPants 대시 변형 없이 안전하게 `<code>` 요소로 파싱합니다.
 */
export const homeCopy = {
  ariaIntro: '소개',
  eyebrow: 'YouTube 게시용 CLI',
  heroTitle: '터미널에서 YouTube 동영상을 업로드, 수정, 게시하십시오.',
  heroLead:
    '먼저 YouTube 제한 사항에 맞춰 유효성을 검사한 뒤 자동 재개 기능으로 비공개 업로드하고, 썸네일·자막·재생목록·다국어 현지화를 관리합니다. `--dry-run`과 `--json`으로 안전하게 자동화할 수 있습니다.',
  primaryCta: '시작하기 →',
  secondaryCta: '명령어 및 옵션',
  installNotes: {
    npm: 'Node.js 22+ · `@ytup/*`를 통해 현재 OS와 CPU에 맞는 자체 포함 네이티브 바이너리만 설치합니다. .NET 런타임이 필요하지 않습니다.',
    dotnet:
      '.NET 10 SDK+ · Windows, macOS, Linux(`x64`/`arm64`)용 자체 포함 RID 패키지를 제공합니다.',
    npx: '전역 설치 없이 필요할 때 바로 실행합니다. 반드시 범위가 지정된 `@ytup/cli`를 사용하십시오(`-y`는 npm 설치 확인 프롬프트를 건너뜁니다).',
    dnx: 'nuget.org에서 바로 실행합니다(.NET 10 SDK+). `ytup` 명령어와 플래그 앞에 `--`를 유지하십시오.',
  },
  ariaCapabilities: '핵심 기능',
  capabilitiesKicker: '핵심 기능',
  features: [
    {
      num: '01',
      title: '비공개 우선 및 자동 재개',
      body: '모든 동영상을 먼저 비공개로 업로드하고 썸네일·자막·재생목록을 적용한 뒤 게시하거나 예약 공개합니다. 중간에 실패해도 다시 실행하면 멈춘 지점부터 매끄럽게 재개합니다.',
    },
    {
      num: '02',
      title: '변경 전후 비교 기반 수정',
      body: '`ytup update`로 이미 업로드된 동영상을 수정하고 `--dry-run`으로 메타데이터·다국어 현지화·자막·재생목록·예약 공개의 변경 전후 비교를 미리 봅니다.',
    },
    {
      num: '03',
      title: '최소 권한 OAuth 및 PKCE',
      body: 'PKCE(S256), 루프백 `state` 검증, DPAPI/`0600` 보호 저장소, 선택적 `--upload-only` 권한 범위를 갖춘 데스크톱 앱 OAuth 클라이언트를 사용합니다.',
    },
    {
      num: '04',
      title: '다중 계정 프로필과 기본값',
      body: '여러 Google 계정과 YouTube 채널을 이름 지정 프로필로 분리해 진행 상태를 격리하고, 프로필마다 재사용 가능한 `ytup defaults`를 관리합니다.',
    },
    {
      num: '05',
      title: '다국어 현지화 지원',
      body: 'VS Code JSON Schema 자동 완성 지원과 함께 다국어 제목과 `descriptionFile` 항목을 작성, 병합, 수정, 제거합니다.',
    },
    {
      num: '06',
      title: 'AI 에이전트 스킬 및 /llms.txt',
      body: '안전 장치가 적용된 네 개의 에이전트 스킬(Copilot CLI, Claude Code, Codex, Cursor, Gemini)과 기계 판독 가능한 `--json` 및 호스팅 `/llms.txt`를 제공합니다.',
    },
  ],
  ariaSections: '문서 섹션',
  sectionsKicker: '문서 둘러보기 (Diátaxis)',
  routes: [
    {
      slug: 'getting-started/quickstart',
      label: '시작하기',
      title: '빠른 시작 및 OAuth 설정',
      body: '`--dry-run`으로 로컬에서 미리 보고 npm 또는 .NET으로 설치한 뒤 Google Cloud 데스크톱 OAuth를 한 번만 구성합니다.',
    },
    {
      slug: 'guides/uploading',
      label: '가이드',
      title: '업로드, 수정 및 자동화',
      body: '프로필, 다국어 현지화, CI 스크립트, AI 코딩 에이전트를 다루는 작업 중심 워크플로를 안내합니다.',
    },
    {
      slug: 'reference/commands',
      label: '레퍼런스',
      title: '명령어, 스키마 및 할당량',
      body: '전체 CLI 플래그, JSON 메타데이터 우선순위, YouTube API 유효성 검사 규칙, 일일 할당량 비용을 정리했습니다.',
    },
    {
      slug: 'architecture/overview',
      label: '아키텍처',
      title: '보안 및 공급망',
      body: '재개 가능한 업로드 파이프라인, OAuth PKCE/DPAPI 보안 모델, RID/npm 패키징, Trusted Publishing을 다룹니다.',
    },
  ],
};
