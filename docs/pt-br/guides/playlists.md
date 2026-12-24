# Gerenciar playlists

Liste, inspecione, crie e atualize playlists do YouTube — e visualize, adicione, remova ou reordene os vídeos delas — diretamente do terminal, com diffs de leitura antes da gravação, estimativas de cota e escopos OAuth de menor privilégio.

> [!NOTE]
> O `ytup` intencionalmente **não** inclui exclusão de playlists (`playlists.delete`). Assim como em `upload` e `update`, a exclusão destrutiva permanece no YouTube Studio. (`ytup playlist remove` apenas desvincula uma entrada de vídeo de uma playlist e nunca exclui o vídeo nem a playlist.)

## Listar e inspecionar playlists

Liste as playlists pertencentes ao canal conectado (`youtube.readonly`, 1 unidade de cota por página de 50):

```bash
ytup playlist list
ytup playlist list --privacy public --limit 10
ytup playlist list --json
```

Inspecione os metadados, as localizações e os itens de vídeo de uma playlist pelo ID da playlist, por `youtube.com/playlist?list=...` ou por uma URL do YouTube Studio:

```bash
ytup playlist show --playlist-id PL1234567890abcd

ytup playlist show \
  --playlist-id https://www.youtube.com/playlist?list=PL1234567890abcd \
  --items \
  --limit 25
```

Cada linha de item exibe a **posição baseada em 1** (`#`), o título, o ID do vídeo, a privacidade e o ID do item da playlist (`Item ID`, útil para desambiguar entradas duplicadas com `playlist remove --item-id` ou `playlist move --item-id`).

## Criar uma playlist

Crie uma playlist interativamente (prompts guiados para título, descrição opcional, privacidade e localizações opcionais):

```bash
ytup playlist create
```

Ou passe as opções diretamente, visualizando uma prévia local com `--dry-run` primeiro (nenhuma chamada de rede e nenhuma gravação em `~/.ytup`):

```bash
ytup playlist create \
  --title ".NET Deep Dives" \
  --description-file playlist-desc.md \
  --privacy unlisted \
  --language en \
  --localized-title "ko=.NET 딥다이브" \
  --localized-description "ko=.NET 심화 영상 모음입니다." \
  --dry-run
```

Substitua `--dry-run` por `--yes` (ou confirme interativamente) para criar a playlist (`playlists.insert`, 50 unidades, `youtube.force-ssl`). Omitir `--privacy` usa `private` como padrão.

Você também pode armazenar os metadados da playlist em um arquivo JSON validado por esquema (consulte [`samples/playlist.json`](../../../samples/playlist.json) e [Metadados JSON e esquema](../reference/metadata-schema.md#metadados-json-de-playlist---meta)) e passar `--meta` para `playlist create` ou `playlist update` (as flags da CLI sobrescrevem os valores do JSON):

```bash
ytup validate --playlist playlist.json

ytup playlist create \
  --meta playlist.json \
  --dry-run

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --meta playlist.json \
  --dry-run
```

## Atualizar metadados da playlist

O `ytup playlist update` lê o estado atual da playlist (`playlists.list`, 1 unidade, `youtube.readonly`), exibe um diff antes/depois e aplica as alterações em uma única chamada `playlists.update` (50 unidades, `youtube.force-ssl`):

```bash
# Visualize uma prévia das alterações sem gravar
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --title ".NET Deep Dives (2026)" \
  --privacy public \
  --dry-run

# Editor interativo de seleção de campos
ytup playlist update --playlist-id PL1234567890abcd
```

Limpe campos opcionais ou mescle/remova localizações:

```bash
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --clear-description

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --localized-title "ja=.NET ディープダイブ" \
  --remove-localization ko
```

- **Campos não alterados são preservados automaticamente**: o método `playlists.update` do YouTube limpa `description`, `defaultLanguage` e `localizations` sempre que são omitidos da requisição (mesmo quando `localizations` é omitido de `part`). O `ytup` sempre lê primeiro a playlist atual no YouTube e reenvia os campos não alterados para que editar um título ou a privacidade nunca apague descrições ou traduções existentes.
- **Detecção de ausência de alterações (*no-op*)**: se os valores solicitados já corresponderem ao que está no YouTube, o `ytup` encerra com código `0` sem gastar cota de gravação.
- **Aviso de incompatibilidade de canal**: se a playlist pertencer a um canal diferente do canal do perfil ativo, o `ytup` exibe um aviso (e define `channelMismatch: true` na saída `--json`) antes de tentar gravar.

## Gerenciar vídeos em uma playlist

Adicione um ou mais vídeos (`playlistItems.insert`, 50 unidades por vídeo adicionado). Vídeos que já estão na playlist são ignorados por padrão; passe `--allow-duplicates` para inserir outra cópia:

```bash
ytup playlist add \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ https://youtu.be/abcDEF123_- \
  --position 1 \
  --dry-run
```

Remova vídeos usando `--video-id` (remove todas as ocorrências desse vídeo na playlist) ou um `--item-id` específico obtido em `playlist show --items`:

```bash
ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ \
  --dry-run

ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --item-id UEx1234567890 \
  --yes --no-input
```

Mova um vídeo para uma nova posição **baseada em 1** (`playlistItems.update`, 50 unidades, apenas `part=snippet` para preservar qualquer nota existente no item):

```bash
ytup playlist move \
  --playlist-id PL1234567890abcd \
  --video-id abcDEF123_- \
  --position 1 \
  --dry-run
```

Se o mesmo vídeo aparecer várias vezes na playlist, `playlist move` lista as posições e os IDs de item correspondentes e pede que você passe `--item-id <id>`.

## Principais restrições

- **Posições baseadas em 1**: `playlist show --items`, `playlist add --position` e `playlist move --position` usam posições baseadas em 1 (`1` = primeiro vídeo). O `ytup` converte internamente para o campo `snippet.position` baseado em 0 do YouTube.
- **Ordenação manual obrigatória para posições**: o YouTube aplica `--position` em `add` e `move` somente quando a opção **Ordenação** (*Ordering*) da playlist está definida como **Manual** no YouTube Studio.
- **Limite de título da playlist**: de 1 a **150 caracteres** (em vídeos, o limite é 100), sem `<`, `>` nem separador de linha Unicode (`U+2028`).
- **Tags de palavras-chave de playlist**: descontinuadas e sem suporte na YouTube Data API v3, portanto o `ytup` não expõe uma flag `--tags` em `playlist`.
- **Apenas playlists padrão do usuário**: o YouTube permite `playlists.update` somente em playlists padrão do usuário (prefixo `PL`) e favoritos legados (prefixo `FL`); playlists do sistema falham com `playlistOperationUnsupported`.

Consulte [Comandos e opções](../reference/commands.md#comandos-playlist) para todos os subcomandos e flags de `playlist`, e [Limites e cota da YouTube API](../reference/limits-and-quota.md) para regras de validação e custos de cota.
