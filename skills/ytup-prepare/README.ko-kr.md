# ytup Prepare

[English](README.md) | 한국어 | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 이 스킬의 용도

대본, 메모 또는 `.srt`/`.vtt` 자막을 바탕으로 `video.json`, `description.md`, 챕터 타임스탬프, 태그, 자막, 다국어 `localizations`를 작성하고, YouTube API 할당량을 전혀 사용하지 않고 로컬에서 `ytup validate`와 `ytup upload --dry-run --no-input --json`이 오류 없이 통과할 때까지 유효성을 검사합니다.

전체 워크플로, YouTube 유효성 검사 규칙, 안전 경계는 [SKILL.md](SKILL.md)를 참고하십시오.

## GitHub Copilot CLI로 설치

GitHub Copilot CLI가 설치되어 있다면 터미널에서 다음 명령어를 실행합니다.

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-prepare@ytup
```

이미 `justinyoo/ytup` 마켓플레이스를 등록했다면 첫 번째 명령어는 건너뛰십시오. 전체 `ytup@ytup` 컬렉션을 설치했다면 이 스킬이 이미 포함되어 있습니다.

다른 에이전트, 설치 방법, 로컬 체크아웃은 [AI 에이전트와 함께 쓰기](../../docs/ko-kr/guides/ai-agent-skills.md)를 참고하십시오.

## 사용 예시

GitHub Copilot CLI 세션에서 다음과 같이 입력해 보십시오.

```text
/ytup-prepare keynote.mp4용 en.srt를 바탕으로 video.json, description.md 및 한국어 다국어 현지화 초안을 작성하고, upload --dry-run이 오류 없이 통과할 때까지 검증하십시오.
```
