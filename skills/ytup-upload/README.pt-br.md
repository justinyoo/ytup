# ytup Upload

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | Português (Brasil)

## Para que serve esta skill

Envia, agenda, retoma ou reinicia com segurança um vídeo no YouTube usando `ytup upload`. O fluxo verifica o perfil e o canal ativos, apresenta o plano estruturado de `--dry-run --no-input --json` (etapas, escopos OAuth, cota, visibilidade), exige aprovação explícita do usuário antes de executar com `--yes` e orienta a retomada caso alguma etapa falhe.

Consulte [SKILL.md](SKILL.md) para o fluxo completo, os detalhes de cota e as barreiras de segurança.

## Instalar com o GitHub Copilot CLI

Com o GitHub Copilot CLI instalado, execute estes comandos no terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-upload@ytup
```

Se você já registrou o marketplace `justinyoo/ytup`, pule o primeiro comando. Se instalou a coleção completa `ytup@ytup`, esta skill já está incluída.

Para outros agentes, métodos de instalação e clones locais, consulte [Uso com agentes de IA](../../docs/pt-br/guides/ai-agent-skills.md).

## Uso

Em uma sessão do GitHub Copilot CLI, experimente:

```text
/ytup-upload Mostre a prévia e envie talk.mp4 com video.json para o meu perfil "work".
```
