# ytup Prepare

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | Português (Brasil)

## Para que serve esta skill

Elabora e valida `video.json`, `description.md`, marcações de capítulos, tags, legendas e `localizations` multilíngues a partir de roteiros, anotações ou legendas `.srt`/`.vtt` — localmente, com consumo zero de cota da API do YouTube — até que `ytup validate` e `ytup upload --dry-run --no-input --json` passem sem erros.

Consulte [SKILL.md](SKILL.md) para o fluxo completo, as regras de validação do YouTube e as barreiras de segurança.

## Instalar com o GitHub Copilot CLI

Com o GitHub Copilot CLI instalado, execute estes comandos no terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-prepare@ytup
```

Se você já registrou o marketplace `justinyoo/ytup`, pule o primeiro comando. Se instalou a coleção completa `ytup@ytup`, esta skill já está incluída.

Para outros agentes, métodos de instalação e clones locais, consulte [Uso com agentes de IA](../../docs/pt-br/guides/ai-agent-skills.md).

## Uso

Em uma sessão do GitHub Copilot CLI, experimente:

```text
/ytup-prepare Crie video.json, description.md e a localização em coreano a partir de en.srt para keynote.mp4, e valide até que upload --dry-run passe com zero erros.
```
