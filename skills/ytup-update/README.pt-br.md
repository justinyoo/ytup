# ytup Update

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | Português (Brasil)

## Para que serve esta skill

Edita metadados, `localizations` (mesclar ou remover), miniatura personalizada, faixas de legenda (`captions.insert` / `captions.update`), playlists ou visibilidade/agendamento de um vídeo já enviado ao YouTube usando `ytup update`. O fluxo sempre exibe a prévia do diff antes/depois e a estimativa de cota com `--dry-run --no-input --json` antes de solicitar confirmação explícita para aplicar as alterações.

Consulte [SKILL.md](SKILL.md) para o fluxo completo, as restrições da API e as barreiras de segurança.

## Instalar com o GitHub Copilot CLI

Com o GitHub Copilot CLI instalado, execute estes comandos no terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-update@ytup
```

Se você já registrou o marketplace `justinyoo/ytup`, pule o primeiro comando. Se instalou a coleção completa `ytup@ytup`, esta skill já está incluída.

Para outros agentes, métodos de instalação e clones locais, consulte [Uso com agentes de IA](../../docs/pt-br/guides/ai-agent-skills.md).

## Uso

Em uma sessão do GitHub Copilot CLI, experimente:

```text
/ytup-update Mostre a prévia da atualização de https://youtu.be/dQw4w9WgXcQ com um título revisado em coreano e a legenda ko-fixed.srt, exiba o diff e aplique depois que eu confirmar.
```
