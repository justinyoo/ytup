# Scripts e automação

Acione o `ytup` de forma confiável em scripts de shell, pipelines de CI e agentes de programação usando `--no-input`, `--yes`, `--dry-run` com escopo definido, saída `--json` legível por máquina e códigos de saída previsíveis.

## Execução não interativa

Inspeção legível por máquina e prévias com `--dry-run`:

```bash
ytup auth status --json
ytup validate video.json --json
```

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --dry-run --no-input --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --dry-run --no-input --json
```

Execução real não interativa:

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --no-input --yes --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --no-input --yes --json
```

- `--no-input` desativa todos os prompts e nunca abre o navegador: valores obrigatórios ausentes ou falta de login encerram com código `2` ou `3`.
- Sem um terminal interativo — ou sempre que `--json` for passado — o `ytup` recusa executar operações destrutivas ou gravações reais no YouTube, a menos que você passe explicitamente `--yes` (`upload`, `update`, `playlist create`/`update`/`add`/`remove`/`move`) ou `--force` (`auth init` ao substituir um client ID diferente, `auth remove`).
- **Comandos que aceitam `--no-input`**: `auth init`, `auth remove`, `upload`, `update` e todos os subcomandos de `playlist` (`list`, `show`, `create`, `update`, `add`, `remove`, `move`). Todos os demais comandos são não interativos quando `--json` é passado ou quando executados sem TTY (observe que `auth login` ainda abre o navegador para consentimento OAuth do usuário quando o login é necessário).

## `--dry-run` com escopo definido

`--dry-run` é aceito em comandos de escrita que exibem uma prévia de alterações em arquivos, estado ou YouTube:

- **Com suporte**: `upload`, `update`, `playlist create`, `playlist update`, `playlist add`, `playlist remove`, `playlist move`, `auth init`, `auth logout`, `auth remove`, `defaults set` e `defaults clear`.
- **Sem suporte**: comandos somente leitura (`auth status`, `auth list`, `defaults show`, `playlist list`, `playlist show`, `validate`, `schema`), além de `auth login` (fluxo OAuth interativo) e `auth switch` (troca simples do ponteiro de perfil ativo).

Garantias de rede e gravação em `--dry-run`:

- `upload --dry-run`, `playlist create --dry-run` e os comandos locais `auth`/`defaults --dry-run` **não exigem login**, não contatam nenhum serviço externo e não gravam nada em `~/.ytup`.
- `update --dry-run` e `playlist update`/`add`/`remove`/`move --dry-run` fazem login com permissão de leitura (`youtube.readonly`, mais `youtube.force-ssl` se legendas de vídeo forem inspecionadas) para buscar os valores atuais no YouTube e calcular o diff antes/depois sem gravar nada.

## Saída `--json` legível por máquina

Todos os comandos, exceto `schema` (que já emite JSON Schema bruto), oferecem suporte a `--json`.

- Grava um único objeto JSON UTF-8 indentado na **saída padrão (stdout)**, mantendo tabelas do Spectre, marcação ANSI, prompts e barras de progresso fora do stdout.
- Toda resposta inclui `command` (por exemplo `"upload"`, `"update"`, `"auth status"`) e `ok` (`true` ou `false`), além de `dryRun` nos comandos que aceitam `--dry-run`.
- Propriedades opcionais nulas são omitidas. Valores de tokens, refresh tokens e segredos de cliente nunca são serializados.
- Erros de parsing, erros de validação e falhas em tempo de execução emitem um envelope de erro estruturado com segredos ocultados, preservando o código de saída exato do processo.

### Exemplo: `ytup validate --json`

```json
{
  "command": "validate",
  "ok": true,
  "file": "/path/to/video.json",
  "issues": []
}
```

### Exemplo: `ytup upload --dry-run --no-input --json`

```json
{
  "command": "upload",
  "ok": true,
  "dryRun": true,
  "profile": "default",
  "alreadyUploaded": false,
  "restart": false,
  "resuming": false,
  "privacy": "unlisted",
  "visibility": "Unlisted",
  "video": {
    "path": "/path/to/demo.mp4",
    "bytes": 10485760
  },
  "metadata": {
    "title": "Building AI apps with .NET",
    "descriptionCharacters": 240,
    "descriptionLines": 8,
    "tags": ["dotnet", "ai"],
    "combinedTagLength": 9,
    "tagsMaxCombinedCharacters": 500,
    "categoryId": "28",
    "category": "28 (Science & Technology)",
    "language": "en",
    "localizations": [],
    "captions": [],
    "privacy": "unlisted",
    "visibility": "Unlisted"
  },
  "steps": [
    {
      "kind": "upload",
      "title": "Upload the video as private",
      "apiCalls": "videos.insert",
      "quotaUnits": 0,
      "scope": "youtube.upload",
      "resumes": false
    },
    {
      "kind": "publish",
      "title": "Publish as unlisted",
      "apiCalls": "videos.list, videos.update",
      "quotaUnits": 51,
      "scope": "youtube.force-ssl"
    }
  ],
  "quota": {
    "units": 51,
    "dailyLimit": 10000,
    "videoInsertCalls": 1,
    "videoInsertDailyLimit": 100
  },
  "authorization": {
    "signedIn": true,
    "requiredScopes": ["youtube.force-ssl", "youtube.upload"],
    "grantedScopes": ["email", "openid", "youtube.force-ssl"],
    "missingScopes": []
  }
}
```

### Exemplo: resposta de erro estruturada

Quando um comando falha com `--json`, o stdout contém um envelope de erro com segredos ocultados (`ok: false`) e o processo encerra com o [código de saída](../reference/commands.md#códigos-de-saída) correspondente:

```json
{
  "command": "upload",
  "ok": false,
  "exitCode": 2,
  "error": "Title must be at most 100 characters.",
  "hint": "Run 'ytup --help' for usage.",
  "issues": [
    {
      "severity": "error",
      "field": "title",
      "message": "Title must be at most 100 characters."
    }
  ]
}
```

Falhas de envio ou atualização em tempo de execução também podem preencher `videoId` e `step` para que os scripts registrem o vídeo privado enviado parcialmente e programem a retomada.

## Códigos de saída

| Código de saída | Significado | Ação típica do script |
| --- | --- | --- |
| `0` | Sucesso, incluindo `--dry-run`, "já enviado" e "nada a alterar". | Prosseguir. |
| `1` | Falha no envio, atualização ou API, ou confirmação recusada. | Inspecionar `error`/`step`/`videoId`; corrigir e executar novamente para retomar. |
| `2` | Metadados ou opções inválidos, valor obrigatório ausente ou `--yes`/`--force` ausente. | Corrigir `issues` ou adicionar uma flag de confirmação explícita. |
| `3` | Login necessário ou com falha (incluindo expiração de 7 dias do token em Teste). | Autenticar novamente com `ytup auth login`. |
| `130` | Cancelado com Ctrl+C / SIGTERM. | Seguro executar novamente depois para retomar. |

## Variáveis de ambiente

- `YTUP_HOME`: caminho absoluto que sobrescreve `~/.ytup` (útil para workspaces isolados de CI ou testes).
- `YTUP_PROFILE`: sobrescreve o perfil ativo no shell atual.
- `YTUP_CLIENT_SECRET`: sobrescreve o caminho do arquivo OAuth `client_secret.json`.

Para integração com agentes de programação com IA, consulte [Uso com agentes de IA](ai-agent-skills.md).
