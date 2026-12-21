# ytup Setup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | Português (Brasil)

## Para que serve esta skill

Detecta ou instala o `ytup`, orienta a configuração de OAuth de App para computador no Google Cloud, gerencia perfis de múltiplas contas/canais e padrões de envio por perfil (`ytup defaults`) e resolve problemas de autenticação ou de permissões de arquivos sem expor credenciais em `~/.ytup`.

Consulte [SKILL.md](SKILL.md) para o fluxo completo, os comandos com `--json`/`--dry-run` e as barreiras de segurança.

## Instalar com o GitHub Copilot CLI

Com o GitHub Copilot CLI instalado, execute estes comandos no terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-setup@ytup
```

Se você já registrou o marketplace `justinyoo/ytup`, pule o primeiro comando. Se instalou a coleção completa `ytup@ytup`, esta skill já está incluída.

Para outros agentes, métodos de instalação e clones locais, consulte [Uso com agentes de IA](../../docs/pt-br/guides/ai-agent-skills.md).

## Uso

Em uma sessão do GitHub Copilot CLI, experimente:

```text
/ytup-setup Verifique minha instalação do ytup e o status de autenticação e ajude-me a configurar os padrões de envio do perfil "work".
```
