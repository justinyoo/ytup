# ytup Upload

[English](README.md) | 한국어 | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 이 스킬의 용도

`ytup upload`를 사용해 YouTube 동영상을 안전하게 업로드, 예약 공개, 재개 또는 재시작합니다. 이 워크플로는 활성 프로필과 채널을 확인하고 구조화된 `--dry-run --no-input --json` 계획(실행 단계, OAuth 권한 범위, 할당량, 공개 상태)을 제시한 뒤, `--yes`로 실행하기 전에 명시적 사용자 승인을 요구하며, 단계 실패 시 재개 복구를 안내합니다.

전체 워크플로, 할당량 세부 정보, 안전 경계는 [SKILL.md](SKILL.md)를 참고하십시오.

## GitHub Copilot CLI로 설치

GitHub Copilot CLI가 설치되어 있다면 터미널에서 다음 명령어를 실행합니다.

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-upload@ytup
```

이미 `justinyoo/ytup` 마켓플레이스를 등록했다면 첫 번째 명령어는 건너뛰십시오. 전체 `ytup@ytup` 컬렉션을 설치했다면 이 스킬이 이미 포함되어 있습니다.

다른 에이전트, 설치 방법, 로컬 체크아웃은 [AI 에이전트와 함께 쓰기](../../docs/ko-kr/guides/ai-agent-skills.md)를 참고하십시오.

## 사용 예시

GitHub Copilot CLI 세션에서 다음과 같이 입력해 보십시오.

```text
/ytup-upload "work" 프로필에 video.json을 사용해 talk.mp4 업로드 계획을 미리 보고 업로드하십시오.
```
