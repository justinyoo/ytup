# Documentação do ytup

[English](../README.md) | [한국어](../ko-kr/README.md) | [日本語](../ja-jp/README.md) | [简体中文](../zh-cn/README.md) | [Español](../es-es/README.md) | Português (Brasil)

Documentação do `ytup`, organizada pelo framework Diátaxis: comece pela configuração, siga guias orientados a tarefas, consulte regras exatas de comandos e esquemas na referência ou examine a arquitetura e o design de segurança.

## Primeiros passos

- [Início rápido](getting-started/quickstart.md) — visualize uma prévia com `--dry-run`, instale seu cliente OAuth, faça login e execute seu primeiro envio ou atualização
- [Instalação](getting-started/installation.md) — instale via npm ou .NET, execute sem instalar (`npx` / `dnx`) ou compile a partir do código-fonte
- [Configuração do Google Cloud](getting-started/google-cloud-setup.md) — crie e instale um cliente OAuth de App para computador, configure múltiplas contas, resolva problemas de login ou revogue o acesso

## Guias

- [Enviar vídeos](guides/uploading.md) — prompts interativos, opções de linha de comando, metadados JSON, retomada e `--restart`
- [Atualizar vídeos enviados](guides/updating.md) — edite metadados, localizações, miniaturas, legendas, playlists e visibilidade com diffs antes/depois
- [Gerenciar playlists](guides/playlists.md) — liste, inspecione, crie e atualize playlists, e adicione, remova ou reordene os vídeos delas
- [Perfis e padrões de envio](guides/profiles-and-defaults.md) — gerencie várias contas do Google e canais do YouTube com padrões reutilizáveis por perfil
- [Títulos e descrições localizados](guides/localizations.md) — crie, mescle, atualize e remova metadados multilíngues
- [Scripts e automação](guides/automation.md) — `--no-input`, `--yes`, `--dry-run` com escopo definido, saída `--json` legível por máquina e códigos de saída
- [Uso com agentes de IA](guides/ai-agent-skills.md) — instale e use as Agent Skills do `ytup` no GitHub Copilot CLI, Claude Code, Codex, Cursor e Gemini CLI

## Referência

- [Comandos e opções](reference/commands.md) — tabelas de opções por comando (`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), opções comuns, variáveis de ambiente, ordenação de opções e códigos de saída
- [Metadados JSON e esquema](reference/metadata-schema.md) — estrutura do arquivo de metadados, precedência de mesclagem de campos, resolução de caminhos e preenchimento automático de esquema no VS Code
- [Limites e cota da YouTube API](reference/limits-and-quota.md) — regras de validação, particularidades de tags e descrições, limites de legendas, tabela de cota diária e escopos OAuth e limitações da API

## Arquitetura e segurança

- [Visão geral da arquitetura](architecture/overview.md) — componentes do repositório (`.NET`, `npm/`, `skills/`, `website/`), pipelines de envio e atualização, cancelamento, estado de retomada, design de `--json`/`--dry-run` e testes
- [Design de segurança](architecture/security.md) — OAuth PKCE e `state`, menor privilégio, armazenamento DPAPI/`0600`, ocultação de segredos e `InputFileGuard`
- [Distribuição e lançamento](architecture/distribution-and-release.md) — cadeia de suprimentos, empacotamento NuGet por RID e binários nativos npm, CI/CD, Trusted Publishing e distribuição multiagente de skills
