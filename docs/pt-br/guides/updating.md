# Atualizar vídeos enviados

Edite metadados, localizações, miniatura personalizada, legendas, playlists ou visibilidade de um vídeo já enviado ao YouTube diretamente do terminal, com um diff antes/depois e uma estimativa de cota antes de gravar.

## Fluxos comuns

Edite o título e as tags usando o ID ou a URL do vídeo (`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/` ou URL do YouTube Studio):

```bash
ytup update \
  --video-id https://youtu.be/dQw4w9WgXcQ \
  --title "Updated title" \
  --tags dotnet ai
```

Resolva o ID do vídeo a partir de um arquivo enviado anteriormente com o `ytup` no perfil selecionado:

```bash
ytup update \
  --video demo.mp4 \
  --description-file description.md
```

Reutilize um arquivo de metadados de envio (ignora `"video"` quando `--video-id` é informado e pula miniaturas e legendas inalteradas) ou abra o editor interativo de seleção de campos:

```bash
# Reutilize um arquivo de metadados de envio
ytup update --video-id dQw4w9WgXcQ --meta video.json

# Editor interativo de seleção de campos
ytup update --video-id dQw4w9WgXcQ
```

Visualize uma prévia do diff antes/depois sem gravar nada (requer login com permissão de leitura):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --title "New title" \
  --dry-run
```

Atualize o título de uma localização (preservando sua descrição e os demais idiomas) ou remova um idioma:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

Substitua uma faixa de legenda não ASR existente (ou adicione uma nova) e atualize a associação a playlists:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --caption ko=ko-fixed.srt \
  --playlist PLnew... \
  --remove-playlist PLold...
```

Limpe campos opcionais ou cancele uma publicação agendada:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --clear-description \
  --clear-tags
```

```bash
ytup update --video-id dQw4w9WgXcQ --privacy private
```

## Comportamento principal

- **Somente os campos especificados são alterados**: `ytup update` lê os metadados atuais do vídeo via `videos.list`, mescla apenas os campos informados (**opções da CLI > JSON `--meta` > valores atuais no YouTube**), envia apenas as partes alteradas em uma única chamada `videos.update` (50 unidades) e encerra normalmente (`0`) sem gravar se nada divergir.
- **Os padrões do perfil nunca são aplicados**: `ytup defaults` aplica-se somente ao `ytup upload`, portanto editar um campo nunca sobrescreve as configurações existentes de um vídeo enviado com os padrões do perfil.
- **Reutilização de JSON `--meta`**:
  - Quando `--video-id` é informado, a propriedade `"video"` do arquivo é ignorada (mesmo que o arquivo de vídeo local não exista mais).
  - Quando nem `--video-id` nem `--video` são passados na linha de comando, o `ytup` usa a propriedade `"video"` de `--meta` para localizar o ID do vídeo salvo no estado de envio do perfil selecionado.
  - Miniaturas e legendas de `--meta` cujas impressões digitais correspondem ao estado de envio salvo são ignoradas automaticamente. Passe `--force-thumbnail`, ou informe `--thumbnail` ou `--caption` na linha de comando, para forçar o reenvio.
  - Definir `"description": ""` ou `"tags": []` em `--meta` (ou passar `--clear-description` / `--clear-tags`) limpa esses campos na atualização.
- **Mesclagem de localizações por idioma**: atualizar o título de um idioma existente preserva a descrição dele no YouTube (e vice-versa), mantendo os outros idiomas intactos. Adicionar um novo idioma exige tanto o título quanto a descrição. `--remove-localization <lang>` exclui idiomas individuais, inclusive ao remover a última localização não padrão. Consulte [Títulos e descrições localizados](localizations.md).
- **Legendas e playlists**:
  - `--caption lang=file` substitui uma faixa de legenda enviada correspondente via `captions.update` (450 unidades, **limite de 20 MiB**) ou adiciona uma nova faixa via `captions.insert` (400 unidades, limite de 100 MiB). Faixas de legenda geradas por reconhecimento automático de fala (ASR) são ignoradas e nunca substituídas.
  - `--playlist` verifica primeiro a participação atual (`playlistItems.list`) e adiciona o vídeo apenas às playlists em que ele ainda não está (50 unidades cada). `--remove-playlist` remove os itens correspondentes via `playlistItems.delete` (50 unidades cada).
- **Aviso de incompatibilidade de canal**: se o vídeo de destino pertencer a um canal do YouTube diferente do canal conectado no perfil selecionado, o `ytup` exibe um aviso (e define `channelMismatch: true` na saída `--json`), pois o YouTube normalmente rejeita gravações com HTTP 403. Troque de perfil ou passe `--profile <name>` antes de aplicar.
- **Cancelamento de agendamento**: passar `--privacy private` (ou `unlisted`/`public`) sem `--publish-at` cancela uma publicação agendada existente; omitir opções de visibilidade preserva o agendamento.
- **Permissões de menor privilégio**:
  - `--dry-run` exige apenas `youtube.readonly` (mais `youtube.force-ssl` somente quando legendas são inspecionadas).
  - Atualizações somente de miniatura exigem `youtube.readonly` e `youtube.upload`.
  - Gravações de metadados, localizações, legendas e playlists exigem `youtube.force-ssl`.

Consulte [Comandos e opções](../reference/commands.md#comando-update) para a tabela completa de opções de `update`, e [Limites e cota da YouTube API](../reference/limits-and-quota.md) para custos de cota e restrições do YouTube (como bloqueios do recurso Testar e comparar títulos).
