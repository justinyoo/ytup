# Skills de agentes de IA do ytup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | Português (Brasil)

Este diretório contém quatro Agent Skills focadas que orientam agentes de programação com IA nos fluxos de trabalho do `ytup` usando `--no-input`, `--dry-run` com escopo definido e saída `--json` legível por máquina, mantendo as credenciais em `~/.ytup` estritamente fora de alcance.

## Fluxo de trabalho típico

```mermaid
flowchart LR
    A["<b>ytup-setup</b><br/>OAuth, perfis, padrões"] --> B["<b>ytup-prepare</b><br/>video.json e validação<br/>(local, cota 0)"]
    B --> C["<b>ytup-upload</b><br/>dry-run -> aprovação -> envio"]
    C --> D["<b>ytup-update</b><br/>diff real -> aprovação -> edição"]
```

## Skills disponíveis

| Skill | Fluxo de trabalho | Comandos cobertos | Barreira de segurança |
| --- | --- | --- | --- |
| [`ytup-setup`](ytup-setup/README.pt-br.md) ([`SKILL.md`](ytup-setup/SKILL.md)) | Detecta ou instala o `ytup` (`ytup`, `npx -y @ytup/cli`, `dnx ytup --`), orienta a configuração de OAuth de App para computador no Google Cloud, gerencia perfis e `ytup defaults` e resolve problemas de autenticação ou avisos de permissão. | `auth *`, `defaults *` | Transfere o login no navegador para o usuário; nunca lê nem imprime `~/.ytup`; exibe prévias de alterações com `--dry-run --json`. |
| [`ytup-prepare`](ytup-prepare/README.pt-br.md) ([`SKILL.md`](ytup-prepare/SKILL.md)) | Elabora e valida iterativamente `video.json`, `description*.md`, capítulos, tags, legendas e `localizations` multilíngues a partir de roteiros, anotações ou legendas `.srt`/`.vtt`. | `validate`, `schema`, `upload --dry-run` | Somente local, consumo zero de cota da API — seguro para iterar livremente. |
| [`ytup-upload`](ytup-upload/README.pt-br.md) ([`SKILL.md`](ytup-upload/SKILL.md)) | Verifica o `--profile` e o canal de destino, mostra a prévia de etapas/escopos/cota e envia, agenda, retoma ou reinicia um vídeo. | `auth status`, `upload` | Exige confirmação explícita do usuário em `upload --dry-run --no-input --json` antes de executar com `--yes`. |
| [`ytup-update`](ytup-update/README.pt-br.md) ([`SKILL.md`](ytup-update/SKILL.md)) | Inspeciona um vídeo enviado, mostra a prévia do diff antes/depois campo a campo e o custo de cota e atualiza metadados, `localizations`, miniatura, legendas, playlists ou visibilidade. | `auth status`, `update` | Exige confirmação explícita do usuário em `update --dry-run --no-input --json` antes de executar com `--yes`. |

## Instalar com o GitHub Copilot CLI

Adicione `justinyoo/ytup` como marketplace e instale o plugin completo da coleção:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

Ou navegue e instale um plugin de skill individual:

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

Escolha a coleção completa `ytup@ytup` ou plugins individuais para evitar instalações duplicadas. Para `npx skills`, clones locais e instalação nativa no **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor** e **Gemini CLI**, consulte [Uso com agentes de IA](../docs/pt-br/guides/ai-agent-skills.md).

## Estrutura de diretórios

```text
skills/
├── README.md               # Esta visão geral
└── <skill-name>/
    ├── SKILL.md            # Instruções oficiais para o agente (frontmatter YAML + fluxo de trabalho)
    ├── README.md           # Visão geral para humanos, instalação no Copilot CLI e prompt de uso
    ├── plugin.json         # Manifesto individual de plugin do Copilot ("skills": "./")
    ├── references/         # Documentos de referência autocontidos para instalação independente
    ├── evals/<skill-name>/ # Especificação de avaliação de capacidade do Vally (eval.yaml)
    ├── thumbnail.svg       # Código-fonte editável da miniatura 1024x1024
    └── thumbnail.png       # Miniatura PNG 1024x1024 estritamente validada
```

Cada diretório de skill é autocontido para que instalações individuais de plugins funcionem de maneira independente e atendam à verificação de especificação `valid-refs` do Vally. Manifestos de coleção multiagente (`plugin.json`, `marketplace.json`, `.claude-plugin/`, `.agents/plugins/`, `.codex-plugin/`, `.cursor-plugin/` e `gemini-extension.json`) ficam na raiz do repositório.

## Validação local

```sh
# Testes de paridade de manifestos, conformidade de chunks PNG, linha de base de CI e política de links
node --test "tests/skills/*.test.mjs"

# Lint estático opcional do Vally para especificação, referências e eval-spec
npm ci --prefix .github/tools/vally --ignore-scripts
node .github/scripts/lint-skills.mjs skills
for spec in skills/*/evals/*/eval.yaml; do
  .github/tools/vally/node_modules/.bin/vally lint --eval-spec "$spec" --strict
done
```

Consulte [CONTRIBUTING.md](../CONTRIBUTING.md) e [README.pt-br.md](../README.pt-br.md) para instruções completas de compilação e testes do repositório.
