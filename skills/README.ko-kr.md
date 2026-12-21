# ytup AI 에이전트 스킬

[English](README.md) | 한국어 | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

이 디렉터리에는 네 개의 전문 에이전트 스킬(Agent Skills)이 들어 있습니다. 각 스킬은 AI 코딩 에이전트가 `~/.ytup`의 자격 증명에는 절대 접근하지 않으면서 `--no-input`, 범위 지정 `--dry-run`, 기계 판독 가능한 `--json` 출력을 사용해 `ytup` 워크플로를 안전하게 실행하도록 안내합니다.

## 일반적인 워크플로

```mermaid
flowchart LR
    A["<b>ytup-setup</b><br/>OAuth, 프로필, 기본값"] --> B["<b>ytup-prepare</b><br/>video.json 및 유효성 검사<br/>(로컬, 할당량 0)"]
    B --> C["<b>ytup-upload</b><br/>드라이 런 -> 승인 -> 업로드"]
    C --> D["<b>ytup-update</b><br/>라이브 비교 -> 승인 -> 수정"]
```

## 제공 스킬

| 스킬 | 워크플로 | 다루는 명령어 | 안전 경계 |
| --- | --- | --- | --- |
| [`ytup-setup`](ytup-setup/README.ko-kr.md) ([`SKILL.md`](ytup-setup/SKILL.md)) | `ytup`(`ytup`, `npx -y @ytup/cli`, `dnx ytup --`)을 감지하거나 설치하고, Google Cloud 데스크톱 OAuth 설정을 안내하며, 프로필과 `ytup defaults`를 관리하고 인증 또는 권한 경고를 해결합니다. | `auth *`, `defaults *` | 브라우저 로그인을 사용자에게 위임하고 `~/.ytup`을 절대 읽거나 출력하지 않으며, 변경 작업은 `--dry-run --json`으로 미리 봅니다. |
| [`ytup-prepare`](ytup-prepare/README.ko-kr.md) ([`SKILL.md`](ytup-prepare/SKILL.md)) | 대본, 메모 또는 `.srt`/`.vtt` 자막을 바탕으로 `video.json`, `description*.md`, 챕터, 태그, 자막, 다국어 `localizations`를 작성하고 반복적으로 유효성을 검사합니다. | `validate`, `schema`, `upload --dry-run` | 로컬 전용, API 할당량 0단위 — 자유롭게 반복 수정할 수 있습니다. |
| [`ytup-upload`](ytup-upload/README.ko-kr.md) ([`SKILL.md`](ytup-upload/SKILL.md)) | 대상 `--profile`과 채널을 확인하고 실행 단계/권한 범위/할당량을 미리 본 뒤 동영상을 업로드, 예약 공개, 재개 또는 재시작합니다. | `auth status`, `upload` | `--yes`로 실행하기 전에 `upload --dry-run --no-input --json` 결과에 대한 명시적 사용자 확인이 필요합니다. |
| [`ytup-update`](ytup-update/README.ko-kr.md) ([`SKILL.md`](ytup-update/SKILL.md)) | 업로드된 동영상을 조회하고 필드별 변경 전후 비교(Diff)와 예상 할당량을 미리 본 뒤 메타데이터, `localizations`, 썸네일, 자막, 재생목록 또는 공개 상태를 수정합니다. | `auth status`, `update` | `--yes`로 실행하기 전에 `update --dry-run --no-input --json` 결과에 대한 명시적 사용자 확인이 필요합니다. |

## GitHub Copilot CLI로 설치

`justinyoo/ytup`을 마켓플레이스로 추가한 뒤 전체 컬렉션 플러그인을 설치합니다.

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

또는 개별 스킬 플러그인을 탐색하여 설치할 수 있습니다.

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

중복 설치를 방지하려면 전체 `ytup@ytup` 컬렉션과 개별 플러그인 중 하나만 선택하십시오. `npx skills`, 로컬 체크아웃 및 **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor**, **Gemini CLI**에서의 기본 설치 방법은 [AI 에이전트와 함께 쓰기](../docs/ko-kr/guides/ai-agent-skills.md)를 참고하십시오.

## 디렉터리 구조

```text
skills/
├── README.md               # 영문 개요 (한국어: README.ko-kr.md)
└── <skill-name>/
    ├── SKILL.md            # 공식 에이전트 지침 (YAML 프런트매터 + 워크플로)
    ├── README.md           # 사용자용 개요, Copilot CLI 설치, 사용 프롬프트
    ├── plugin.json         # 개별 Copilot 플러그인 매니페스트 ("skills": "./")
    ├── references/         # 단독 설치를 위한 자체 포함 레퍼런스 문서
    ├── evals/<skill-name>/ # Vally 역량 평가 명세 (eval.yaml)
    ├── thumbnail.svg       # 편집 가능한 1024x1024 썸네일 원본
    └── thumbnail.png       # 엄격히 검증된 1024x1024 PNG 썸네일
```

각 스킬 디렉터리는 개별 플러그인 설치가 단독으로 동작하고 Vally의 `valid-refs` 명세 검사를 충족하도록 자체 포함 구조로 구성되어 있습니다. 크로스 에이전트 컬렉션 매니페스트(`plugin.json`, `marketplace.json`, `.claude-plugin/`, `.agents/plugins/`, `.codex-plugin/`, `.cursor-plugin/`, `gemini-extension.json`)는 리포지토리 루트에 위치합니다.

## 로컬 유효성 검사

```sh
# 매니페스트 일치성, PNG 청크 준수, CI 기준선 및 링크 정책 테스트
node --test "tests/skills/*.test.mjs"

# 선택적 정적 Vally 명세, 참조 및 평가 명세 린트
npm ci --prefix .github/tools/vally --ignore-scripts
node .github/scripts/lint-skills.mjs skills
for spec in skills/*/evals/*/eval.yaml; do
  .github/tools/vally/node_modules/.bin/vally lint --eval-spec "$spec" --strict
done
```

전체 리포지토리 빌드 및 테스트 방법은 [CONTRIBUTING.md](../CONTRIBUTING.md)와 [README.ko-kr.md](../README.ko-kr.md)를 참고하십시오.
