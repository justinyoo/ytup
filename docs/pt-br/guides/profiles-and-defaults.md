# Perfis e padrões de envio

Gerencie várias contas do Google e canais do YouTube (incluindo canais de Conta de marca) com perfis nomeados e armazene padrões de envio reutilizáveis em nível de canal para cada perfil.

## Perfis e múltiplas contas

Um **perfil** é um login nomeado que representa uma conta do Google e um canal do YouTube. Um login anterior de conta única é detectado automaticamente como o perfil `default`, sem necessidade de migração.

### Regras de nomenclatura

Os nomes de perfil usam **kebab-case** com **correspondência insensível a maiúsculas/minúsculas** e **exibição com preservação de maiúsculas/minúsculas**:

- Caracteres permitidos: letras ASCII (`a`–`z`, `A`–`Z`), dígitos (`0`–`9`) e hifens simples (`-`), até 64 caracteres.
- Dígitos iniciais são permitidos (por exemplo, `2nd-channel`, `work`, `matdaAIga`, `team-2026`).
- A correspondência ignora maiúsculas/minúsculas (`--profile matdaaiga` encontra `matdaAIga`), enquanto a grafia original informada é preservada na exibição (`default` é sempre em minúsculas).
- `default` é apenas o nome sugerido para o primeiro perfil (e detectado automaticamente em logins anteriores ao suporte a perfis); ele pode ser removido como qualquer outro perfil.
- Hifens no início ou no fim (`-work`, `work-`), hifens consecutivos (`work--2`), espaços, separadores de caminho, nomes com mais de 64 caracteres e nomes de dispositivo reservados do sistema operacional (`con`, `nul`, `com1`, etc.) são rejeitados.

### Escolher e alternar perfis

A resolução de perfil segue esta ordem de precedência:

1. `--profile <name>` na linha de comando
2. Variável de ambiente `YTUP_PROFILE`
3. Perfil ativo salvo por `ytup auth switch --profile <name>` (definido automaticamente no primeiro `ytup auth login`, ou `default` quando existe um login legado)

Comportamento interativo de `ytup auth login`:

- **Primeiro login (ainda sem perfis)**: solicita um nome de perfil (padrão: `default`) e o define como ativo.
- **Perfil ativo expirado ou desconectado**: conecta novamente o perfil ativo diretamente.
- **Perfil ativo já conectado** (sem `--profile` nem `--force`): oferece cancelar, adicionar um novo perfil (sugerindo `default`, `default-1`, …) ou fazer login novamente. Com `--profile`, pergunta `[y/N] (N)` antes de refazer o login.
- **Fazer login em um perfil não ativo**: passe `--switch` para ativá-lo imediatamente; caso contrário, um terminal interativo exibe `Switch active profile to '<name>'? [y/N] (N)`.

Faça login, alterne e inspecione perfis:

```bash
# Primeiro login: solicita um nome de perfil (padrão: 'default')
# e o define como ativo
ytup auth login

# Faça login em uma segunda conta ou canal de Conta de marca
# (adicione --switch para ativar imediatamente)
ytup auth login --profile work --switch

# Alterne o perfil ativo mais tarde (precisa já existir)
ytup auth switch --profile work

# Inspecione todos os perfis, o perfil ativo ou um perfil específico
ytup auth list
ytup auth status
ytup auth status --profile work
```

Execute um envio ou uma atualização pontual para outro perfil sem alternar o perfil ativo:

```bash
ytup upload \
  --profile work \
  --video demo.mp4 \
  --title "Work demo"
```

Encerre a sessão ou remova permanentemente um perfil:

```bash
# Encerre a sessão de um perfil ou de todos os perfis conectados
# (mantém os padrões de envio e os arquivos de cliente OAuth)
ytup auth logout --profile work
ytup auth logout --all

# Remova permanentemente um perfil (token, padrões, progresso salvo
# e qualquer cliente OAuth específico do perfil)
ytup auth remove --profile work
```

O progresso de envio é isolado por perfil, permitindo enviar o mesmo arquivo de vídeo para vários canais sem que o segundo canal informe `"Nothing to do"` (nada a fazer). Para atribuir a um perfil seu próprio projeto e cota do Google Cloud, consulte [Cliente OAuth opcional por perfil](../getting-started/google-cloud-setup.md#cliente-oauth-opcional-por-perfil).

## Padrões de envio do perfil

Cada perfil pode armazenar padrões reutilizáveis em nível de canal, de modo que alternar de perfil traz automaticamente as configurações usuais daquele canal.

Configure padrões para o perfil `work`:

```bash
ytup defaults set --profile work \
  --category "Science & Technology" \
  --language ko \
  --tags dotnet ai \
  --playlist "PL..." \
  --privacy unlisted \
  --made-for-kids false \
  --description-file ./channel-footer.md
```

Visualize prévias, inspecione ou limpe padrões:

```bash
# Visualize uma prévia das alterações antes de salvar
ytup defaults set --profile work --privacy public --dry-run

# Exiba os padrões do perfil ativo ou de um perfil nomeado
# ('show' é opcional)
ytup defaults
ytup defaults show --profile work

# Limpe campos individuais ou todos os padrões
ytup defaults clear --profile work --description --tags
ytup defaults clear --profile work --all
```

### Campos padrão compatíveis

`--description` (`-d`), `--description-file` (armazenado como caminho absoluto), `--tags`, `--category`, `--language`, `--playlist`, `--privacy` (`private`, `unlisted`, `public`), `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable` e `--license`.

Campos específicos de cada vídeo (`--video`, `--title`, `--localized-title`, `--localized-description`, `--localized-description-file`, `--thumbnail`, `--caption`, `--publish-at`) são excluídos intencionalmente.

### Como os padrões funcionam

- `defaults set` mescla de forma incremental com os padrões existentes e valida cada campo antes de salvar. Definir `--description` substitui qualquer `--description-file` salvo, e vice-versa.
- Durante `ytup upload`, opções da CLI, valores JSON de `--meta` e prompts interativos sobrescrevem os padrões do perfil campo a campo (incluindo `description` e `tags`). Consulte [Precedência de mesclagem de valores](../reference/metadata-schema.md#precedência-de-mesclagem-de-valores).
- No modo guiado interativo (`ytup upload`):
  - Recusar o editor de descrição mantém a descrição padrão; abrir o editor o pré-preenche com a descrição padrão ou o arquivo de descrição como modelo editável.
  - Deixar as tags vazias mantém as tags padrão.
  - A privacidade padrão aparece primeiro no seletor de visibilidade.
- Os padrões de envio do perfil aplicam-se **apenas a `ytup upload`** — nunca a `ytup update`.
- Os padrões são preservados por `ytup auth logout` e `ytup auth logout --all`, e removidos somente por `ytup defaults clear` ou `ytup auth remove`.
