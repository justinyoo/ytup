# ytup Update

[English](README.md) | 한국어 | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## 이 스킬의 용도

`ytup update`를 사용해 이미 업로드된 YouTube 동영상의 메타데이터, `localizations`(병합 또는 제거), 맞춤 썸네일, 자막 트랙(`captions.insert` / `captions.update`), 재생목록, 공개 상태 또는 예약 공개를 수정합니다. 적용 확인을 요청하기 전에 항상 `--dry-run --no-input --json`으로 변경 전후 비교(Diff)와 예상 할당량을 미리 보여 줍니다.

전체 워크플로, API 제약 사항, 안전 경계는 [SKILL.md](SKILL.md)를 참고하십시오.

## GitHub Copilot CLI로 설치

GitHub Copilot CLI가 설치되어 있다면 터미널에서 다음 명령어를 실행합니다.

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-update@ytup
```

이미 `justinyoo/ytup` 마켓플레이스를 등록했다면 첫 번째 명령어는 건너뛰십시오. 전체 `ytup@ytup` 컬렉션을 설치했다면 이 스킬이 이미 포함되어 있습니다.

다른 에이전트, 설치 방법, 로컬 체크아웃은 [AI 에이전트와 함께 쓰기](../../docs/ko-kr/guides/ai-agent-skills.md)를 참고하십시오.

## 사용 예시

GitHub Copilot CLI 세션에서 다음과 같이 입력해 보십시오.

```text
/ytup-update https://youtu.be/dQw4w9WgXcQ 동영상의 한국어 제목과 자막 ko-fixed.srt 수정 사항을 미리 보고 변경 전후 비교를 보여 준 뒤, 확인을 받으면 적용하십시오.
```
