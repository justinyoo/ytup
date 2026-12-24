# Visão geral da arquitetura

Objetivos de design, estrutura do repositório, pipelines de envio e atualização, cancelamento, estado de retomada, detalhes internos da automação legível por máquina e cobertura de testes do `ytup`.

## Objetivos e escopo

O `ytup` é uma ferramenta de linha de comando em .NET 11 (distribuída tanto como ferramenta global do .NET quanto como pacote npm com binário nativo em Node.js, acompanhada de skills para agentes de IA) para enviar, atualizar e publicar vídeos no YouTube diretamente pelo terminal.

Principais objetivos de design:

- Enviar, anexar miniatura, legendas e playlist e publicar ou agendar em um único comando.
- Manter vídeos como **privados** até que todas as etapas anteriores sejam concluídas com sucesso.
- Retomar a partir da etapa que falhou ou foi interrompida ao executar novamente, com isolamento por perfil de conta/canal.
- Editar vídeos já enviados com segurança por meio de diffs de leitura-mesclagem-gravação (`ytup update`), sem sobrescrever campos não relacionados.
- Validar localmente contra os limites do YouTube antes de gastar cota da API.
- Atender tanto fluxos humanos (prompts interativos, opções de CLI, metadados JSON) quanto automação por scripts e agentes (`--no-input`, `--yes`, `--dry-run` com escopo definido, `--json`).
- Evitar vulnerabilidades de OAuth, armazenamento de tokens e manipulação de arquivos encontradas em ferramentas semelhantes (consulte [Design de segurança](security.md)).

Fora de escopo: um servidor MCP, substituição do arquivo de mídia de um vídeo enviado, telas finais, cards, faixas de áudio dubladas (multilíngues), miniaturas por idioma e tags por idioma (consulte [Recursos sem suporte na YouTube Data API v3 pública](../reference/limits-and-quota.md#recursos-sem-suporte-na-youtube-data-api-v3-pública)).

## Arquitetura do repositório

```mermaid
flowchart TB
    subgraph Agents["Skills de agentes de IA - skills/"]
        Skills["ytup-setup, ytup-prepare, ytup-upload, ytup-update"]
        Manifests["Manifestos de plugins e marketplaces multiagente"]
    end
    subgraph Npm["Distribuição npm - npm/"]
        Launcher["Launcher Node.js ytup.js"]
    end
    subgraph Cli["YouTubeUpload.Cli - dotnet tool"]
        Cmd["Comandos System.CommandLine"]
        Ui["Prompts, tabelas e progresso Spectre.Console"]
        JsonOut["DTOs --json gerados na compilação"]
    end
    subgraph Core["YouTubeUpload.Core"]
        Meta["Metadata: modelo, contexto JSON, esquema, mesclagem, validação"]
        Prof["Profiles: nomes, configuração, identidade, padrões de envio"]
        Up["Upload: planejador, orquestrador, armazenamento de estado, IYouTubeClient"]
        Upd["Update: patch, validador, planejador, orquestrador"]
        Sec["Security: caminhos do app, arquivos protegidos, guarda de entrada, ocultador"]
        Auth["Auth: Google OAuth, armazenamento de tokens, segredos do cliente"]
        Api["Api: GoogleYouTubeClient"]
    end
    Skills --> Launcher
    Skills --> Cmd
    Launcher --> Cmd
    Cmd --> Ui
    Cmd --> JsonOut
    Cmd --> Meta
    Cmd --> Prof
    Cmd --> Up
    Cmd --> Upd
    Cmd --> Auth
    Upd --> Up
    Upd --> Meta
    Upd --> Sec
    Up --> Sec
    Prof --> Sec
    Auth --> Prof
    Auth --> Sec
    Api --> Up
```

- **`src/YouTubeUpload.Core`**: modelos de metadados (`VideoMetadata`, `PlaylistMetadata`), contexto de geração de código-fonte de `System.Text.Json` e exportador de JSON Schema, parsing de referências de vídeo/playlist, mesclagem e validação, nomenclatura/configuração/armazenamento de padrões de perfil, planejadores e orquestradores de envio, atualização e playlists (`Playlists/`), `IYouTubeClient` e `GoogleYouTubeClient`, OAuth e primitivas de segurança.
- **`src/YouTubeUpload.Cli`**: comandos `System.CommandLine` (`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), prompts e renderizadores `Spectre.Console`, modelos de saída `--json` gerados na compilação (`CliJsonModels.cs` / `CliJsonContext.cs`) e empacotamento como ferramenta `.NET tool`.
- **`npm/`**: launcher Node.js sem dependências (`@ytup/cli`) e scripts de empacotamento e smoke test que reutilizam os seis binários RID autocontidos produzidos por `YouTubeUpload.Cli` (consulte [Distribuição e lançamento](distribution-and-release.md)).
- **`skills/`** e manifestos de plugin na raiz: quatro Agent Skills autocontidas (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`), referências, avaliações de capacidade Vally e manifestos de marketplace/plugin multiagente.
- **`website/`**: site de documentação estático em Astro + Starlight publicado no GitHub Pages. Um loader personalizado da Content Layer (`website/src/loaders/ytupDocsLoader.ts`) lê `docs/` diretamente como fonte única de verdade, transformando links relativos, callouts, abas sincronizadas de instalação/shell, diagramas Mermaid e wrappers de rolagem de tabelas, enquanto `sync-assets.mjs` publica `/schemas/ytup.schema.json` e `/schemas/ytup-playlist.schema.json`, e `starlight-llms-txt` gera `/llms*.txt`.
- **`tests/YouTubeUpload.Tests`**, **`npm/tests/`**, **`tests/skills/`** e **`website/tests/`**: suítes de testes automatizados offline em .NET e Node.js.

### Identidade única da ferramenta (`AppName`)

O nome da ferramenta, `ytup`, é definido uma única vez como `AppName` em [`Directory.Build.props`](../../../Directory.Build.props) e exposto ao código via metadados do assembly (`AppInfo`). Ele controla:

- o ID do pacote NuGet, `ToolCommandName` e o nome do assembly da CLI (`ytup.exe` / `ytup.dll`);
- o nome do comando nas linhas de uso de `--help` e nas dicas práticas (`"Run 'ytup auth login'"`);
- a pasta de configurações `~/.ytup` e o prefixo das variáveis de ambiente (`YTUP_HOME`, `YTUP_CLIENT_SECRET`, `YTUP_PROFILE`);
- os nomes dos arquivos de esquema (`ytup.schema.json`, `ytup-playlist.schema.json`), a entropia DPAPI do Windows e o nome da aplicação do cliente de API.

`ytup` estava disponível no NuGet, PyPI, crates.io e Homebrew em dezembro de 2026; no npm, o filtro de similaridade do servidor bloqueia `ytup` sem escopo, de modo que o pacote npm é publicado como `@ytup/cli` mantendo o comando `ytup`. Alterar `AppName` move a pasta de configurações e muda a entropia DPAPI, tornando ilegíveis logins e progresso salvo existentes.

### Modelo de metadados, esquema e exemplo de teste

- `VideoMetadata` e `PlaylistMetadata` são records C# desserializados com geração de código-fonte de `System.Text.Json`. Os JSON Schemas correspondentes são gerados a partir dos mesmos records usando `System.Text.Json.Schema.JsonSchemaExporter`, anotados com descrições e limites do YouTube e versionados em [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) e [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json). `SchemaTests` falha se qualquer um dos arquivos versionados divergir do respectivo modelo.
- [`samples/video.json`](../../../samples/video.json) fornece uma fixture completa para `--dry-run` local de envio (vídeo de teste de 10 segundos, `description.md`, `description-ko.md`, localização em coreano, miniatura 1280×720, legendas em inglês e coreano, sem agendamento com expiração), e [`samples/playlist.json`](../../../samples/playlist.json) fornece uma fixture para `--dry-run` local de playlist que reutiliza os arquivos de descrição em inglês e coreano. O vídeo foi gerado com o padrão `testsrc2` do ffmpeg e um tom de 440 Hz:

  ```bash
  ffmpeg \
    -f lavfi -i testsrc2=size=1280x720:rate=30 \
    -f lavfi -i sine=frequency=440:sample_rate=48000 \
    -t 10 \
    -c:v libx264 -pix_fmt yuv420p \
    -c:a aac -b:a 128k \
    -movflags +faststart \
    video.mp4
  ```

## Fluxo de envio

```mermaid
flowchart LR
    A["Validar"] --> B["Resumo + confirmar"]
    B --> C["Autorizar escopos"]
    C --> D["Enviar como privado<br/>retomável"]
    D --> E["Miniatura"]
    E --> F["Legendas"]
    F --> G["Playlist"]
    G --> H{"Publicar"}
    H -->|"public/unlisted"| I["videos.update privacidade"]
    H -->|"agendado"| J["videos.update private + publishAt"]
    H -->|"private"| K["Sem alteração"]
```

1. **Validar** os metadados mesclados localmente (consulte [Limites e cota da YouTube API](../reference/limits-and-quota.md)).
2. **Planejar**: calcula as etapas restantes em relação ao progresso salvo, os escopos OAuth necessários e o custo de cota; exibe o resumo e pede confirmação (`--yes` pula a confirmação; execuções não interativas sem `--yes` recusam o envio).
3. **Enviar** via `videos.insert` como envio retomável em blocos de 8 MB (tempo limite de 10 minutos por bloco), sempre com `privacyStatus: private`. Envia `part=snippet,status` por padrão, ou `part=snippet,status,localizations` quando `localizations` não está vazio, sem chamada extra de API.
4. **Miniatura** via `thumbnails.set`.
5. **Legendas** via `captions.insert`, uma por faixa.
6. **Playlist** via `playlistItems.insert`.
7. **Publicar**: para `public` ou `unlisted`, busca o status atual com `videos.list` e chama `videos.update` com a nova privacidade; para agendamento, envia `private` mais `publishAt` (reconfirmando que o carimbo de data/hora ainda está no futuro); para `private`, não envia nada.
8. Exibe a URL de visualização e a URL do YouTube Studio (ou emite JSON com `--json`).

Qualquer falha interrompe a execução antes da etapa de publicação para que o vídeo permaneça privado.

### Preservação dos campos de status

`videos.update` substitui toda a parte `status` e redefine campos mutáveis omitidos. Por isso, a etapa de publicação copia todos os campos mutáveis (`embeddable`, `license`, `publicStatsViewable`, `selfDeclaredMadeForKids`, `containsSyntheticMedia`) de `videos.list`, sobrescrevendo apenas o que você especificou. Em `videos.insert`, apenas os campos especificados são enviados, de modo que booleanos não definidos permaneçam ausentes. `madeForKids` é somente leitura e nunca é enviado. `publishAt` é formatado em UTC RFC 3339 (`2028-01-15T00:00:00Z`), pois a biblioteca cliente do Google, de outro modo, serializa deslocamentos como `+09`.

### Estado de retomada e isolamento por perfil

O progresso é salvo após cada etapa em `~/.ytup` — nunca ao lado do vídeo — porque pode conter a URI da sessão de envio retomável, que funciona como uma credencial ao portador (*bearer capability*). Os arquivos de estado usam a mesma proteção que os tokens OAuth (consulte [Armazenamento de tokens e estado](security.md#armazenamento-de-tokens-e-estado)):

- O perfil `default` mantém `~/.ytup/state/` e a chave SHA-256 legada de `(caminho canônico, tamanho, horário da última gravação)` para que o estado anterior a perfis seja retomado sem migração.
- Outros perfis armazenam o estado em `~/.ytup/profiles/<name>/state/` com o nome normalizado do perfil combinado na chave, permitindo enviar o mesmo arquivo de vídeo para vários canais de forma independente.
- Editar o arquivo de vídeo altera sua chave e inicia um novo envio.
- Envios interrompidos retomam a partir da URI de sessão salva (iniciando um envio novo se a sessão tiver expirado). Etapas concluídas são ignoradas; miniaturas são reenviadas quando o arquivo muda; faixas de legenda são indexadas por `(language, name)`; a publicação é reexecutada se a visibilidade de destino ou o agendamento mudarem.
- `--restart` ignora o progresso salvo e só o exclui imediatamente antes do início do envio real, de modo que `--restart --dry-run` ou uma confirmação recusada o preservam.
- `UploadState` registra hashes por campo (`title`, `description`, `tags`, `localizations`), além de `category`, `language`, flags de status e impressões digitais dos arquivos de legenda aplicados (`AppliedMetadataState`). Executar `ytup upload` novamente após editar qualquer um desses campos emite um aviso com um comando `ytup update` pronto para execução (arquivos de estado antigos sem hashes gravados não geram falsos avisos).

## Fluxo de atualização

`ytup update` edita um vídeo enviado por meio de um pipeline de leitura-mesclagem-gravação em 5 fases:

1. **Resolução do destino**: resolve `--video-id` (ID simples de 11 caracteres ou URL compatível do YouTube), `--video <file>` (via `UploadState` salvo), o campo `video` de `--meta` (ignorado quando `--video-id` é informado) ou um prompt interativo.
2. **Precedência**: **opções da CLI > JSON `--meta` > valores atuais no YouTube** (ou **seleção interativa de campos > valores atuais no YouTube**). Os padrões de envio do perfil (`ytup defaults`) são omitidos intencionalmente para que edições em um único campo nunca sobrescrevam metadados existentes do vídeo.
3. **Fase 1 — Leitura (menor privilégio)**: conecta com `youtube.readonly` (atendido por `youtube.force-ssl`) e chama `videos.list(part=snippet,status,localizations)`. Emite um aviso `channelMismatch` se o canal do vídeo divergir do canal em cache do perfil ativo. Quando nenhuma edição é passada no modo interativo, exibe os valores atuais e abre o `MultiSelectionPrompt` (`PromptAsync`) do Spectre pré-preenchido com os valores atuais. `captions.list` (`youtube.force-ssl`) e `playlistItems.list` (`youtube.readonly`) são executados sob demanda apenas quando exigidos pelo patch final.
4. **Mesclagem e diff**:
   - **`snippet`**: preserva `title`, `categoryId`, `description`, `tags`, `defaultLanguage` e `defaultAudioLanguage` para que o YouTube não redefina `defaultAudioLanguage` para `en-US`. `--clear-description`/`--clear-tags` (ou `""`/`[]` em `--meta`) limpam campos opcionais.
   - **`status`**: preserva campos mutáveis e sempre envia o `privacyStatus` atual para que vídeos com privacidade forçada ou exclusivos para membros não falhem com `403 forbiddenPrivacySetting`. Definir `--privacy` sem `--publish-at` cancela um agendamento existente.
   - **`localizations`**: mescla por idioma sem diferenciar maiúsculas de minúsculas. Remover a última localização não padrão envia um mapa contendo apenas a entrada do idioma padrão, porque o YouTube ignora um mapa `{}` vazio.
   - **Partes mínimas**: envia apenas as partes alteradas em uma única chamada `videos.update` (50 unidades) ou encerra normalmente (`isNoOp: true`) se nada divergir.
   - **Miniatura, legendas e playlists**: pula miniaturas/legendas inalteradas de `--meta` que correspondam às impressões digitais do estado salvo (sobrescrito por flags da CLI ou `--force-thumbnail`); substitui faixas de legenda não ASR correspondentes via `captions.update` (impondo 20 MiB) ou adiciona novas faixas via `captions.insert`; elimina duplicatas em adições a playlists via `playlistItems.list` e remove os itens correspondentes em `--remove-playlist`.
5. **Resumo, `--dry-run`, confirmação e Fase 2 — Gravação**: renderiza um diff antes/depois, estimativa de cota de leitura + gravação e status de permissões. `--dry-run` interrompe antes de gravar. Antes de aplicar gravações, o `ytup` eleva escopos somente se necessário além do cliente de leitura (`youtube.upload` para apenas miniatura; `youtube.force-ssl` para metadados, legendas ou playlists) e sincroniza qualquer `UploadState` local correspondente.

## Perfis, prompts e cancelamento

### Modelo de armazenamento de perfis

- Os nomes de perfil seguem kebab-case insensível a maiúsculas/minúsculas com preservação de grafia (`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`, máx. 64 caracteres, nomes de dispositivo reservados do SO rejeitados). Caminhos de armazenamento, chaves de token e chaves de estado de envio usam a chave canônica em minúsculas, enquanto `profile.json` preserva a grafia de exibição informada pelo usuário (`default` é sempre em minúsculas).
- O perfil ativo fica em `~/.ytup/config.json`; a identidade em cache por perfil (`accountEmail`, `channelId`, `channelTitle`, `channelHandle`) e os padrões de envio ficam em `~/.ytup/profiles/<name>/profile.json`. Operações de leitura nunca criam diretórios nem arquivos, preservando a garantia de gravação zero para `--dry-run` e `auth status`.

### Segurança e comportamento de espera do editor de descrição

O editor interativo de descrição resolve `$VISUAL`, depois `$EDITOR` e, então, o Bloco de Notas no Windows (`nano` e depois `vi` nos demais sistemas). Arquivos temporários ficam no diretório temporário do usuário e são excluídos ao final. Para evitar sequestro por binários locais (como um `cmd.exe` ou `notepad.exe` plantado em um diretório de projeto), o Bloco de Notas e o `cmd.exe` são iniciados por caminho absoluto de sistema com `NoDefaultCurrentDirectoryInExePath`, e `nano`/`vi` são resolvidos somente a partir de entradas absolutas do `PATH`. Se o editor encerrar em menos de 2 segundos (por exemplo, VS Code sem `--wait` ou Bloco de Notas com abas), o `ytup` aguarda Enter antes de ler o arquivo.

### Cancelamento (`ConsoleCancellation`)

Ctrl+C e SIGTERM cancelam prompts, esperas do editor, esperas de login no navegador e chamadas de API por meio de um `CancellationToken` compartilhado, restaurando o cursor do terminal e encerrando silenciosamente com código `130` (exibindo uma dica de retomada se um envio já tiver sido iniciado). Um segundo Ctrl+C dentro de 500 ms é filtrado por debounce; uma pressão posterior encerra imediatamente.

- `ConsoleCancellation` usa `PosixSignalRegistration`; o manipulador de encerramento interno do `System.CommandLine` é desativado (`ProcessTerminationTimeout = null`), porque um segundo sinal durante a execução de um comando gera uma exceção não tratada.
- Todo prompt interativo usa `PromptAsync(prompt, cancellationToken)` do `Spectre.Console`, pois `Prompt` síncrono bloqueia a thread e não pode ser cancelado.
- No Windows, o editor de descrição é iniciado em seu próprio grupo de processos para que Ctrl+C não dispare o prompt `"Terminate batch job (Y/N)?"` do `cmd.exe` em editores encapsulados em batch, como `code.cmd`.

## `--json` legível por máquina e `--dry-run` com escopo definido

- **`--dry-run` com escopo definido**: anexado apenas a comandos de escrita que exibem prévias de alterações em arquivos, estado ou YouTube (`upload`, `update`, `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`) e omitido em comandos somente leitura (`auth status`, `auth list`, `defaults show`, `validate`, `schema`), `auth login` e `auth switch`. Auxiliares centrais de inspeção sem mutação (`PrivateFile.PreviewRemoveGroupAndOtherAccess`, `ClientSecretsInstaller.InspectPermissions`, `ClientSecretsInstaller.PreviewInvalidatedSignIns`, `ProfileStore.PreviewDeleteProfile`, `ProtectedTokenDataStore.CountAll`/`CountOrphans`) garantem que prévias de `--dry-run` e mutações reais compartilhem exatamente a mesma lógica sem modificar `~/.ytup` nem chamar o Google.
- **`--json` legível por máquina**: suportado em todos os comandos, exceto `schema`. Records DTO tipados (`src/YouTubeUpload.Cli/Json/CliJsonModels.cs`) são serializados pelo `CliJsonContext` gerado na compilação (camelCase, `WhenWritingNull`, indentado) diretamente em `CliEnvironment.Output` (stdout), mantendo tabelas do Spectre, prompts e barras de progresso fora do stdout. Falhas de parsing e exceções emitem um envelope `CliJsonErrorResponse` com segredos ocultados (`command`, `ok: false`, `exitCode`, `error`, opcionais `hint`/`videoId`/`step`/`issues`), preservando os códigos de saída exatos (`0`, `1`, `2`, `3`, `130`). Segredos e tokens nunca fazem parte de nenhum DTO JSON.

## Testes

Todos os testes automatizados rodam completamente offline com fakes — nenhum teste faz login nem contata o YouTube:

- **`.NET` (`dotnet test`, xUnit v3 sobre Microsoft.Testing.Platform via `global.json`)**: cobre parsing de JSON e resolução de caminhos relativos, precedência de mesclagem, cada regra de validação, desvio de esquema (`SchemaTests`), planejamento e satisfação de escopos, ordem de etapas/diff/retomada/preservação de status de `UploadOrchestrator` e `UpdateOrchestrator` contra um `IYouTubeClient` fake, armazenamento protegido de tokens, nomenclatura e resolução com preservação de grafia de perfis, isolamento de tokens/estado/cliente por perfil, identidade em cache, `ytup defaults`, restrição de permissões de `auth init` e invalidação seletiva de tokens, `InputFileGuard` (pontos/espaços finais, nomes 8.3, junções, links simbólicos, hard links, arquivos de perfil), verificação de `state` OAuth e formato PKCE, ocultação de segredos, verificações de README e ícone de pacotes (`PackageReadmeTests`, `PackageIconTests`, `NpmPackageTests`) e execuções ponta a ponta da CLI incluindo `auth`, `defaults`, `upload`, `update`, `--json`, `--dry-run` com escopo definido, prompts guiados, códigos de saída e cancelamento.
- **Launcher npm (`node --test "npm/tests/*.test.mjs"`)**: cobre resolução de plataforma/libc, diagnósticos de dependência opcional ausente, repasse de códigos de saída e tratamento de sinais.
- **Skills de agentes de IA (`node --test "tests/skills/*.test.mjs"` + Vally)**: cobre paridade entre manifestos multiagente, sincronização de versões (`sync-skill-versions.mjs`), validação estrita de chunks PNG 1024×1024, contratos de fluxo e segurança por skill, resolução de links relativos, lint estático de especificação/referências do Vally (`.github/scripts/lint-skills.mjs`) e validação estrita de avaliações de capacidade do Vally (`skills/*/evals/*/eval.yaml`).
- **Site da documentação (`website/`)**: `npm --prefix website test` verifica transformações de links/callouts/abas/Mermaid/tabelas em Markdown e seleção de fontes por idioma; `astro check` valida tipos TypeScript/Astro; `verify-build.mjs` verifica todas as rotas geradas, redirecionamentos de seções, paridade de bytes do esquema hospedado, saídas `/llms*.txt`, renderização somente Light, isolamento de fontes e âncoras internas de títulos.

O CI executa as suítes .NET e npm no Windows, macOS e Ubuntu juntamente com smoke tests nos 3 sistemas operacionais para os pacotes NuGet e npm empacotados; o login real no navegador e envios reais ao YouTube permanecem como verificação manual ponta a ponta.
