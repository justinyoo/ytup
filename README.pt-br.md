# <img src="assets/icon.svg" alt="" width="32" height="32" align="absmiddle" /> ytup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | Português (Brasil)

[![Versão no npm](https://img.shields.io/npm/v/%40ytup%2Fcli?logo=npm&label=npm)](https://www.npmjs.com/package/@ytup/cli)
[![Downloads no npm](https://img.shields.io/npm/d18m/%40ytup%2Fcli?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/@ytup/cli)
[![Versão no NuGet](https://img.shields.io/nuget/v/ytup?logo=nuget&label=NuGet)](https://www.nuget.org/packages/ytup)
[![Downloads no NuGet](https://img.shields.io/nuget/dt/ytup?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/ytup)
[![Estrelas no GitHub](https://img.shields.io/github/stars/justinyoo/ytup?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/ytup)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

O `ytup` é uma ferramenta de linha de comando em .NET 11 que envia, atualiza e publica vídeos no YouTube diretamente do terminal, sem precisar navegar pelo YouTube Studio. Você pode usá-lo de três maneiras:

- **Modo interativo**: execute `ytup upload` ou `ytup update` e responda aos prompts. A descrição abre no seu editor padrão.
- **Opções de linha de comando**: passe título, tags, localizações, miniatura, legendas, playlist e privacidade ou agendamento diretamente pelo terminal.
- **Metadados JSON**: mantenha os metadados em um arquivo JSON com preenchimento automático e validação por esquema no VS Code.

Todo envio é validado primeiro contra os limites do YouTube, enviado como **privado**, atualizado com miniatura, legendas e playlist e somente então alterado para público ou não listado (ou agendado). Se qualquer etapa falhar, o vídeo permanece privado e executar o mesmo comando novamente retoma exatamente de onde parou, inclusive após um envio interrompido. Você também pode editar vídeos já enviados com `ytup update` e gerenciar várias contas do Google e canais do YouTube com **perfis** nomeados (`auth login --profile`, `auth switch --profile`, `auth list`) e padrões de envio por perfil (`ytup defaults`).

## Links rápidos da documentação

- [Site da documentação](https://justinyoo.github.io/ytup/pt-br/) — site Astro Starlight pesquisável com abas de instalação sincronizadas, [JSON Schema hospedado](https://justinyoo.github.io/ytup/schemas/ytup.schema.json) e [`/llms.txt`](https://justinyoo.github.io/ytup/llms.txt)
- [Central da documentação](docs/pt-br/README.md) — índice Diátaxis completo no GitHub (Primeiros passos, Guias, Referência, Arquitetura)
- [Configuração do Google Cloud](docs/pt-br/getting-started/google-cloud-setup.md) — crie e instale seu cliente OAuth, resolva problemas de login ou revogue o acesso
- [Comandos e opções](docs/pt-br/reference/commands.md) — tabelas de opções por comando (`auth`, `defaults`, `upload`, `update`, `validate`, `schema`), opções comuns, variáveis de ambiente e códigos de saída
- [Scripts e automação](docs/pt-br/guides/automation.md) — exemplos com `--no-input`, `--yes`, `--dry-run` com escopo definido e saída `--json` legível por máquina
- [Uso com agentes de IA](docs/pt-br/guides/ai-agent-skills.md) — instale e use as skills de agentes de IA do `ytup` no GitHub Copilot CLI, Claude Code, Codex, Cursor e Gemini CLI
- [Arquitetura e segurança](docs/pt-br/architecture/overview.md) — organização do repositório, fluxos de envio e atualização, [design de segurança](docs/pt-br/architecture/security.md) e [pipeline de lançamento](docs/pt-br/architecture/distribution-and-release.md)
- [Como contribuir](CONTRIBUTING.md) — compilação, testes, empacotamento, lock files, lint de skills e regeneração do esquema

## Requisitos

- **Runtime (escolha um)**:
  - [Node.js 22 LTS](https://nodejs.org/) ou superior (para npm): funciona no Windows, macOS e Linux baseado em glibc, como Debian ou Ubuntu (`x64`/`arm64`).
  - [SDK do .NET 10](https://dotnet.microsoft.com/download) ou superior (para NuGet): os pacotes específicos de plataforma (`x64`/`arm64` no Windows, macOS e Linux baseado em glibc) são autocontidos, portanto não exigem o runtime do .NET 11 separado. Outras plataformas, incluindo Alpine Linux (musl), usam o pacote alternativo dependente de framework e exigem o runtime do .NET 11 ou superior.
- Compilar a partir do código-fonte requer o SDK do .NET 11.
- Uma conta do Google com um canal no YouTube e um projeto no Google Cloud sob seu controle (consulte [Configuração do Google Cloud](docs/pt-br/getting-started/google-cloud-setup.md)).

## Instalação

### Usando npm (Node.js 22+)

Instale `@ytup/cli` globalmente a partir do [npmjs.com](https://www.npmjs.com/package/@ytup/cli) para disponibilizar o comando `ytup`:

```bash
npm install --global @ytup/cli
ytup --help
```

- Para atualizar, execute `npm update --global @ytup/cli`. Para remover, execute `npm uninstall --global @ytup/cli`.
- Para executar sem instalar, use `npx -y @ytup/cli --help` (consulte [Executar sem instalar](docs/pt-br/getting-started/installation.md#executar-sem-instalar)).
- O npm instala apenas o binário nativo autocontido correspondente ao seu sistema operacional e CPU por meio de `optionalDependencies` (`@ytup/*`), sem executar script de `postinstall`.

### Usando .NET (SDK do .NET 10+)

Instale o `ytup` como ferramenta global do .NET a partir do [nuget.org](https://www.nuget.org/packages/ytup):

```bash
dotnet tool install --global ytup
ytup --help
```

- Para atualizar, execute `dotnet tool update --global ytup`. Para remover a ferramenta, execute `dotnet tool uninstall --global ytup`.
- Para executar sem instalar (SDK do .NET 10 ou superior), use `dnx ytup -- --help` (consulte [Executar sem instalar](docs/pt-br/getting-started/installation.md#executar-sem-instalar)).
- Se o shell não encontrar `ytup`, abra um novo terminal e verifique se `~/.dotnet/tools` está no seu `PATH`.
- Para testar uma compilação local de um clone em vez do nuget.org, empacote e execute com `dnx ytup --source ./artifacts/packages --prerelease -- --help` (consulte [Como contribuir](CONTRIBUTING.md) para testes locais de `dotnet tool` e npm).

Ambos os métodos de instalação compartilham a mesma pasta de configurações (`~/.ytup`), de modo que logins, perfis, padrões de envio e progresso salvo são mantidos automaticamente. Se ambos estiverem instalados, a ordem do `PATH` determina qual executável `ytup` será usado.

## Início rápido

```bash
# Experimente o exemplo primeiro: não requer configuração no Google nem login
ytup upload --meta samples/video.json --dry-run

# Uma única vez: crie um cliente OAuth de App para computador (docs/pt-br/getting-started/google-cloud-setup.md) e execute
ytup auth init
ytup auth login

# Envie seu próprio vídeo; o ytup solicita o restante
ytup upload --video my-video.mp4

# Edite metadados, localizações, miniatura, legendas, playlists ou visibilidade de um vídeo enviado
ytup update --video-id https://youtu.be/<video-id> --title "Updated title" --dry-run
```

- `upload --dry-run` não precisa de segredo do cliente nem de login: com `YTUP_HOME` vazio, exibe o plano, encerra com código `0` e não grava nada na pasta de configurações. Por outro lado, `update --dry-run` faz login para ler os valores atuais do vídeo antes de exibir o diff. Os comandos de escrita de `auth` (`init`, `logout`, `remove`) e `defaults` (`set`, `clear`) também aceitam `--dry-run`, e fluxos de agentes e scripts podem passar `--json` para obter saída legível por máquina (consulte [Scripts e automação](docs/pt-br/guides/automation.md)).
- A etapa `ytup upload --video my-video.mp4` envia seu próprio vídeo de forma interativa, em vez do exemplo. O exemplo define uma miniatura personalizada, o que exige um [canal verificado](https://www.youtube.com/verify); em um canal não verificado, a execução para na etapa da miniatura e mantém o vídeo privado.

## Skills de agentes de IA

O `ytup` fornece quatro skills focadas para agentes de IA em [`skills/`](skills/) que orientam agentes de programação na configuração de OAuth e perfis, criação local de metadados, envios seguros com validação prévia por `--dry-run` e atualizações de vídeos publicados usando `--no-input`, `--dry-run` e `--json`.

| Skill | Descrição |
| --- | --- |
| [`ytup-setup`](skills/ytup-setup/README.pt-br.md) | Detecta ou instala o `ytup`, orienta a configuração de OAuth de App para computador no Google Cloud, gerencia perfis e padrões de envio por perfil e resolve problemas de autenticação. |
| [`ytup-prepare`](skills/ytup-prepare/README.pt-br.md) | Elabora e valida `video.json`, `description*.md`, capítulos, tags, legendas e `localizations` multilíngues localmente, sem consumir cota da API. |
| [`ytup-upload`](skills/ytup-upload/README.pt-br.md) | Verifica o perfil e o canal de destino, mostra a prévia de `upload --dry-run --json`, obtém aprovação explícita e envia, agenda ou retoma vídeos. |
| [`ytup-update`](skills/ytup-update/README.pt-br.md) | Mostra a prévia do diff antes/depois e da cota com `update --dry-run --json`, obtém aprovação explícita e edita vídeos já enviados ao YouTube. |

### Instalar com o GitHub Copilot CLI

Adicione este repositório como marketplace e instale o plugin completo da coleção `ytup`:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

Ou navegue e instale um plugin de skill individual (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`):

```sh
copilot plugin marketplace browse ytup
copilot plugin install ytup-prepare@ytup
```

Escolha a coleção completa (`ytup@ytup`) ou os plugins individuais para evitar instalações duplicadas. Para `npx skills`, clones locais e instalação nativa no **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor** e **Gemini CLI**, consulte [Uso com agentes de IA](docs/pt-br/guides/ai-agent-skills.md).

## Segurança

- **OAuth e menor privilégio**: utiliza um cliente de App para computador com PKCE (S256), redirecionamento de loopback `127.0.0.1` com verificação de `state` e tempo limite de 5 minutos. Por padrão, `auth login` solicita `youtube.force-ssl`, `openid` e `email` para que envios, exibição do canal, legendas, playlists e publicação funcionem em um único login. Passe `--upload-only` para solicitar apenas `youtube.upload`, `youtube.readonly`, `openid` e `email` para envios privados e miniaturas. O `ytup` nunca solicita `youtube` nem `youtubepartner`.
- **Proteção de tokens e arquivos**: tokens, progresso de envio, configuração de perfis e `client_secret.json` ficam em `~/.ytup` (DPAPI no Windows; `0600` em uma pasta `0700` nos demais sistemas). Segredos nunca são exibidos, mesmo com `--verbose`, e os arquivos de entrada são verificados contra listas de permissões por tipo e contra a pasta de configurações.
- Consulte [Design de segurança](docs/pt-br/architecture/security.md) para detalhes e [Revogar acesso](docs/pt-br/getting-started/google-cloud-setup.md#revogar-acesso) para sair da conta ou remover o aplicativo.

## Licença

[MIT](LICENSE)
