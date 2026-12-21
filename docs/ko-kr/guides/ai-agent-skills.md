# AI 에이전트와 함께 쓰기

표준 skills CLI나 각 에이전트의 기본 마켓플레이스, 플러그인, 확장 프로그램 워크플로를 통해 네 개의 [`ytup` AI 에이전트 스킬](../../../skills/README.ko-kr.md)(`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`)을 설치하고 사용할 수 있습니다. 중복 설치를 방지하려면 에이전트당 하나의 설치 방법만 선택하십시오.

> **참고:** 각 스킬은 `ytup` CLI(`ytup`, `npx -y @ytup/cli` 또는 `dnx ytup --`)를 호출합니다. `npm install --global @ytup/cli`(Node.js 22+) 또는 `dotnet tool install --global ytup`(.NET 10 SDK+)으로 `ytup`을 전역 설치하거나, 스킬이 필요 시 즉석 실행하도록 둘 수 있습니다.

## 제공 스킬 및 워크플로

네 개의 스킬은 YouTube 게시 수명 주기를 안전 장치가 적용된 네 단계(`ytup-setup` → `ytup-prepare` → `ytup-upload` → `ytup-update`)로 분리합니다.

| 스킬 | 워크플로 | 안전 경계 |
| --- | --- | --- |
| [`ytup-setup`](../../../skills/ytup-setup/README.ko-kr.md) | `ytup`을 감지하거나 설치하고, Google Cloud 데스크톱 OAuth 설정을 안내하며, 프로필 및 `ytup defaults` 관리와 인증·권한 경고 해결을 돕습니다. | 브라우저 로그인을 사용자에게 위임하고 `~/.ytup`을 절대 읽거나 출력하지 않으며, 변경 작업은 `--dry-run --json`으로 미리 봅니다. |
| [`ytup-prepare`](../../../skills/ytup-prepare/README.ko-kr.md) | 대본, 메모 또는 `.srt`/`.vtt` 자막을 바탕으로 `video.json`, `description*.md`, 챕터, 태그, 자막, 다국어 `localizations`를 작성하고 유효성을 검사합니다. | 로컬 전용, YouTube API 할당량 0단위. |
| [`ytup-upload`](../../../skills/ytup-upload/README.ko-kr.md) | 대상 프로필과 채널을 확인하고 실행 단계/권한 범위/할당량을 미리 본 뒤 동영상을 업로드, 예약 공개, 재개 또는 재시작합니다. | `--yes`로 실행하기 전에 `upload --dry-run --no-input --json` 결과에 대한 명시적 사용자 승인이 필요합니다. |
| [`ytup-update`](../../../skills/ytup-update/README.ko-kr.md) | 업로드된 동영상을 조회하고 변경 전후 비교(Diff)와 예상 할당량을 미리 본 뒤 메타데이터, 다국어 현지화, 썸네일, 자막, 재생목록 또는 공개 상태를 수정합니다. | `--yes`로 실행하기 전에 `update --dry-run --no-input --json` 결과에 대한 명시적 사용자 승인이 필요합니다. |

디렉터리 구조와 로컬 스킬 유효성 검사 명령어는 [`skills/README.ko-kr.md`](../../../skills/README.ko-kr.md)와 [리포지토리 개요](../../../README.ko-kr.md#ai-에이전트-스킬)를 참고하십시오.

## skills CLI로 설치

스킬을 사용할 프로젝트 디렉터리에서 표준 [skills 설치 도구](https://github.com/vercel-labs/skills)를 실행합니다. Node.js와 npm이 필요하며 `npx`가 설치 도구를 즉석에서 실행합니다.

GitHub Copilot용 설치:

```sh
npx skills add justinyoo/ytup --skill '*' --agent github-copilot
```

이 명령어는 기본적으로 현재 프로젝트에 설치합니다. 여러 프로젝트에서 공통으로 사용하려면 `-g`를 추가하고, 특정 스킬만 설치하려면 `'*'` 대신 `ytup-prepare` 같은 스킬 이름을 지정하십시오.

다른 코딩 에이전트의 경우 동일한 명령어에서 설치 도구의 [지원 에이전트 목록](https://github.com/vercel-labs/skills/blob/main/README.md#supported-agents)에 맞는 `--agent` 식별자를 사용하십시오.

### 로컬 체크아웃 사용

원격 리포지토리 대신 로컬 클론에서 스킬을 설치하려면 리포지토리 루트에서 실행합니다.

```sh
npx skills add . --skill '*' --agent github-copilot
```

로컬 설치에도 동일한 `--agent` 선택 방식이 적용됩니다. 변경 사항은 설치 도구가 관리하는 복사본이 아니라 항상 `skills/` 아래에서 작성하십시오. 리포지토리를 클론하는 것만으로는 에이전트에 스킬이 설치되지 않습니다.

## 마켓플레이스 및 플러그인으로 설치

이 컬렉션의 플러그인/확장 프로그램 식별자와 마켓플레이스 식별자는 모두 `ytup`입니다. Copilot 마켓플레이스에서는 각 스킬을 이름 그대로(`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`) 개별 플러그인으로도 제공하며, skills CLI에서도 개별 스킬을 선택할 수 있습니다.

관련 플러그인을 지원하는 최신 버전의 에이전트를 사용하고 신뢰 프롬프트를 확인하십시오. 조직 정책에 따라 사용자 지정 마켓플레이스나 로컬 플러그인이 제한될 수 있습니다. 이 리포지토리의 매니페스트는 자체 배포 소스를 정의할 뿐이며 특정 벤더의 공개 마켓플레이스 등재를 의미하지 않습니다.

### GitHub Copilot CLI

GitHub에서 전체 컬렉션을 바로 설치합니다.

```sh
copilot plugin install justinyoo/ytup
```

또는 이 리포지토리를 마켓플레이스로 등록하고 탐색한 뒤 컬렉션을 설치할 수 있습니다.

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin marketplace browse ytup
copilot plugin install ytup@ytup
```

개별 스킬만 설치하려면 등록된 마켓플레이스를 사용합니다.

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

`<skill-name>` 자리에는 `ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update` 중 하나를 입력합니다. 각 `skills/<skill-name>/plugin.json`은 해당 디렉터리의 `SKILL.md`를 가리킵니다. 중복 설치를 방지하려면 전체 `ytup@ytup` 컬렉션과 개별 플러그인 중 하나만 선택하십시오.

설치된 플러그인은 `copilot plugin list`로 확인할 수 있습니다. 위 명령어는 터미널 명령어이며, 대화형 Copilot CLI 세션 안에서는 `/plugin`으로 시작하는 동등한 명령어를 사용합니다. 자세한 내용은 [Copilot 플러그인 설치 가이드](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/plugins-finding-installing)를 참고하십시오.

### Claude Code CLI

대화형 Claude Code 세션 안에서 마켓플레이스를 추가하고 컬렉션 플러그인을 설치합니다.

```text
/plugin marketplace add justinyoo/ytup
/plugin install ytup@ytup
```

`/plugin`을 열어 설치된 플러그인과 적용 범위를 확인합니다. 설치 도구가 안내하는 다시 로드 지침을 따르거나 새 세션을 시작하십시오. 플러그인 스킬에는 네임스페이스가 붙습니다. 예시는 다음과 같습니다.

```text
/ytup:ytup-prepare talk.mp4용 en.srt를 바탕으로 video.json과 description.md 초안을 작성하십시오.
```

마켓플레이스는 [`.claude-plugin/marketplace.json`](../../../.claude-plugin/marketplace.json)에 정의되어 있습니다. 자세한 내용은 [Claude Code 마켓플레이스 설치 가이드](https://code.claude.com/docs/en/discover-plugins)를 참고하십시오.

### Codex CLI 및 ChatGPT desktop

터미널에서 리포지토리 마켓플레이스를 등록합니다.

```sh
codex plugin marketplace add justinyoo/ytup
codex plugin marketplace list
```

대화형 Codex CLI 세션에서 `/plugins`를 실행하고 **ytup YouTube Skills** 마켓플레이스를 선택한 뒤 **ytup**을 설치합니다. 번들된 스킬을 사용하려면 새 세션을 시작하십시오.

ChatGPT desktop 앱의 Codex에서 로컬 체크아웃을 연 경우 [`.agents/plugins/marketplace.json`](../../../.agents/plugins/marketplace.json)이 리포지토리 범위 마켓플레이스를 제공합니다. 로컬 마켓플레이스를 추가하거나 변경한 뒤 앱을 재시작하고 **Plugins**에서 해당 마켓플레이스를 선택해 컬렉션을 설치하십시오. 리포지토리/개인 마켓플레이스 지원 여부는 사용 환경과 워크스페이스 정책에 따라 달라지며 공개 플러그인 디렉터리와는 별개입니다.

자세한 내용은 OpenAI의 [마켓플레이스 설정 레퍼런스](https://developers.openai.com/plugins/build/plugins#add-a-marketplace-from-the-cli)와 [플러그인 설치 가이드](https://learn.chatgpt.com/docs/plugins)를 참고하십시오. Codex IDE 확장 프로그램에서는 네이티브 플러그인을 지원하지 않으므로 해당 워크플로에서는 skills 설치 도구를 사용하십시오.

### Cursor

Cursor는 이 리포지토리 루트의 [에이전트 플러그인 매니페스트](../../../plugin.json)와 [`.cursor-plugin/marketplace.json`](../../../.cursor-plugin/marketplace.json)을 지원합니다. 공식 네이티브 마켓플레이스 절차는 UI에서 진행합니다.

1. Teams 또는 Enterprise 플랜에서 **Dashboard > Plugins > Team Marketplaces > Add Marketplace**를 열고 **Import from Repo**를 선택합니다.
2. `https://github.com/justinyoo/ytup`을 입력하고 **ytup**을 검토한 뒤 마켓플레이스 액세스 권한을 구성합니다(Enterprise 플랜에서는 관리자 승인이 필요할 수 있습니다).
3. Cursor에서 **Customize**를 열고 팀 마켓플레이스에서 **ytup**을 찾아 **Install**을 선택합니다.

팀 마켓플레이스 없이 로컬에서 사용하려면 리포지토리의 플러그인 파일을 `<home>/.cursor/plugins/local/ytup/` 아래에 배치하고 해당 디렉터리 루트에 `plugin.json`과 `skills/`를 두십시오. Cursor를 재시작하거나 **Developer: Reload Window**를 실행한 뒤 **Customize**를 확인합니다. 이 방법을 사용하려면 조직 정책에서 로컬 플러그인 가져오기가 허용되어 있어야 합니다. 로컬 또는 팀 플러그인을 사용할 수 없을 때는 skills CLI를 대안으로 사용할 수 있습니다.

자세한 내용은 [Cursor 플러그인 및 마켓플레이스 가이드](https://cursor.com/docs/plugins)를 참고하십시오.

### Gemini CLI

Gemini는 [`gemini-extension.json`](../../../gemini-extension.json)을 사용해 컬렉션을 확장 프로그램으로 패키징합니다. Git이 설치된 터미널에서 다음 명령어를 실행합니다.

```sh
gemini extensions install https://github.com/justinyoo/ytup
```

설치 후 Gemini CLI를 재시작하고 대화형 세션에서 `/extensions list`로 **ytup**을 확인합니다. `gemini extensions install` 같은 확장 프로그램 관리 명령어는 대화형 세션 내부가 아니라 터미널에서 실행해야 합니다. 자세한 내용은 [Gemini CLI 확장 프로그램 레퍼런스](https://geminicli.com/docs/extensions/reference/)를 참고하십시오.

### 로컬 체크아웃에서 네이티브 플러그인 테스트하기

Copilot CLI, Claude Code, Codex에서는 이 리포지토리 루트에서 작업하면서 **marketplace add** 명령어의 `justinyoo/ytup`을 `.`으로 바꾸고 동일한 마켓플레이스 절차로 설치합니다. Gemini에서는 `gemini extensions install .`을 사용하십시오. Cursor의 로컬 플러그인 디렉터리 절차는 위 섹션을 참고하십시오.

## 기계 판독 가능한 문서(`/llms.txt`)

`ytup` 스킬이 설치되어 있지 않은 AI 에이전트나 LLM과 작업할 때는 문서 웹사이트와 함께 게시되는 호스팅 [`llmstxt.org`](https://llmstxt.org/) 엔드포인트를 직접 안내할 수 있습니다.

- **`https://justinyoo.github.io/ytup/llms.txt`** — 문서 세트 구조화 목차와 호스팅 JSON Schema URL
- **`https://justinyoo.github.io/ytup/llms-full.txt`** — 전체 `ytup` 문서를 단일 Markdown 컨텍스트 파일로 병합한 문서
- **`https://justinyoo.github.io/ytup/llms-small.txt`** — 작은 컨텍스트 윈도우를 위한 축약 문서
- **`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`** — `video.json` 작성 및 유효성 검사용 호스팅 JSON Schema
