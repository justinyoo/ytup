# 현지화

[English](README.md) | 한국어

## 이 스킬의 목적

[`justinyoo/skills`](https://github.com/justinyoo/skills/tree/main/skills/localizations)의 `localizations` 스킬을 `ytup` 저장소 내부용으로 복사·맞춤화한 스킬입니다. `rules/`에 정의된 모든 로케일에 맞게 `ytup`의 루트 `README.md`, `docs/`, `skills/**/README.md`, `website/` 랜딩 페이지 문구를 현지화하며, `.github/localization-state/<locale>.json`에 파일별 SHA-256 베이스라인을 기록합니다.

`ytup` 경로 매핑, 작업 흐름 및 품질 기준은 [SKILL.md](SKILL.md)를 참조하십시오.

## 원본 스킬 설치 (GitHub Copilot CLI)

`justinyoo/skills`의 원본 스킬을 전역 설치하려면 터미널에서 다음 명령을 실행합니다.

```sh
copilot plugin marketplace add justinyoo/skills
copilot plugin install localizations@justinyoo-skills
```

다른 에이전트, 설치 방법, 로컬 체크아웃에 관한 내용은 [스킬 설치 안내서](https://github.com/justinyoo/skills/blob/main/docs/skills-installation-guide.md)를 참조하십시오.

## 사용법

GitHub Copilot CLI 세션에서 다음과 같이 요청합니다.

```text
/localizations 이 프로젝트의 README.md와 docs 디렉터리를 지원되는 모든 로케일로 현지화해 주십시오.
```
