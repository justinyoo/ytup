# ytup Setup

[English](README.md) | 한국어 | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 이 스킬의 용도

`~/.ytup`의 자격 증명을 노출하지 않으면서 `ytup` 설치 상태를 확인하거나 설치하고, Google Cloud 데스크톱 OAuth 설정을 안내하며, 다중 계정·채널 프로필과 프로필별 업로드 기본값(`ytup defaults`)을 관리하고, 인증 또는 파일 권한 문제를 해결합니다.

전체 워크플로, `--json`/`--dry-run` 명령어, 안전 경계는 [SKILL.md](SKILL.md)를 참고하십시오.

## GitHub Copilot CLI로 설치

GitHub Copilot CLI가 설치되어 있다면 터미널에서 다음 명령어를 실행합니다.

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-setup@ytup
```

이미 `justinyoo/ytup` 마켓플레이스를 등록했다면 첫 번째 명령어는 건너뛰십시오. 전체 `ytup@ytup` 컬렉션을 설치했다면 이 스킬이 이미 포함되어 있습니다.

다른 에이전트, 설치 방법, 로컬 체크아웃은 [AI 에이전트와 함께 쓰기](../../docs/ko-kr/guides/ai-agent-skills.md)를 참고하십시오.

## 사용 예시

GitHub Copilot CLI 세션에서 다음과 같이 입력해 보십시오.

```text
/ytup-setup ytup 설치 상태와 인증 상태를 확인하고, "work" 프로필의 업로드 기본값을 구성할 수 있도록 도와주십시오.
```
