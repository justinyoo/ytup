# Limites e cota da YouTube API

Referência única para todas as regras de validação local aplicadas pelo `ytup`, custos de cota e escopos OAuth da YouTube Data API v3, particularidades da plataforma e recursos sem suporte.

## Regras de validação local

`ytup validate` (incluindo `--playlist`), `ytup upload`, `ytup upload --dry-run` e `ytup playlist` executam estas verificações antes de consumir qualquer cota da API (`ytup update` e `ytup playlist update` aplicam as mesmas restrições aos campos editados):

| Campo | Regra rígida (Erro) | Avisos e observações |
| --- | --- | --- |
| `video` | Obrigatório em `upload`. Arquivo existente, extensão de vídeo permitida, no máximo **256 GB**. | Aviso em `validate` se omitido (pode ser passado via `--video`). |
| `title` | Obrigatório em `upload`. **1 a 100 caracteres**, sem `<` nem `>`. | |
| `description` / `descriptionFile` | No máximo **5.000 caracteres** (pontos de código Unicode), sem `<` nem `>`. Arquivo `.txt` ou `.md` de no máximo **64 KB**. Mutuamente exclusivos na mesma origem. | Aviso acima de **5.000 bytes UTF-8** (~1.666 caracteres coreanos, japoneses ou chineses). Consulte [Observação sobre o limite de descrição](#particularidades-da-api-do-youtube). |
| `tags` | Comprimento combinado de no máximo **500 caracteres** segundo a fórmula do YouTube: vírgulas entre tags contam (+1 cada) e qualquer tag com espaço conta +2 pelas aspas. Sem `<`, `>` ou `,` dentro de uma tag. | Avisos para tags que o YouTube aceita mas **descarta silenciosamente**: com mais de **100 caracteres**, caractere único ASCII ou Latin-1 (como `a`) ou duplicadas (duplicatas que diferem apenas em maiúsculas/minúsculas também podem ser descartadas). |
| `thumbnail` | `.jpg`, `.jpeg` ou `.png` com assinatura válida de arquivo JPEG ou PNG; no máximo **50 MB**, ou **2 MB** quando a categoria é Movies (`30`). | Requer um [canal verificado no YouTube](https://www.youtube.com/verify). |
| `captions` | `lang` BCP-47 válido; extensão entre `.srt`, `.vtt`, `.sbv`, `.sub`, `.ttml`, `.dfxp`, `.scc`, `.smi`, `.sami`, `.stl`, `.cap`; no máximo **100 MiB** (`captions.insert`) ou **20 MiB** (`captions.update`); par `(lang, name)` exclusivo; `name` opcional com no máximo **150 caracteres**. | `captions.update` não pode substituir faixas automáticas (ASR). |
| `category` | ID numérico (como `"28"`) ou nome de categoria conhecido (como `"Science & Technology"`). | Opcional; o padrão do YouTube é aplicado se não for definido. |
| `language` | Padrão BCP-47 (`^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$`), como `ko` ou `en-US`. Obrigatório quando `localizations` não está vazio. | Erro em `upload`, aviso em `validate` (pois `--language` ou `ytup defaults` podem fornecê-lo). |
| `localizations` | Chaves BCP-47 exclusivas (comparadas sem diferenciar maiúsculas de minúsculas), todas diferentes de `language`. Cada entrada exige `title` (1–100 caracteres, sem `<>`) e `description` ou `descriptionFile` (não ambos; 1–5.000 caracteres, não apenas espaços em branco, sem `<>`). | Cada descrição localizada também emite aviso acima de 5.000 bytes UTF-8. Enviadas na mesma chamada `videos.insert` (0 cota extra). |
| `playlist` | Formato de ID de playlist válido, URL com o parâmetro de consulta `list` ou URL de playlist do YouTube Studio (`studio.youtube.com/playlist/<id>/...`). | |
| `title` de playlist (`ytup playlist`) | Obrigatório em `playlist create`. **1 a 150 caracteres**, sem `<`, `>` nem separador de linha Unicode (`U+2028`). | Aplica-se aos títulos padrão e localizados da playlist. |
| `localizations` de playlist (`ytup playlist`) | Chaves BCP-47 exclusivas (comparadas sem diferenciar maiúsculas de minúsculas), todas diferentes de `language`. Cada entrada exige `title` (1–150 caracteres); `description` / `descriptionFile` é opcional (0–5.000 caracteres, sem `<>`). | Exige `language` (`snippet.defaultLanguage`) sempre que não estiver vazio. Cada descrição localizada também emite aviso acima de 5.000 bytes UTF-8. |
| `--position` de playlist (`add` / `move`) | Inteiro **baseado em 1** (`1` ou maior; `1` = primeiro vídeo). Em `move`, não deve exceder a quantidade atual de itens. | Emite aviso em `add` se a posição exceder a quantidade atual de itens + 1. Requer ordenação Manual no YouTube Studio. |
| `publish.at` | Deve estar no futuro (ISO 8601; horário local se sem deslocamento). `publish.privacy` deve ser `public` ou omitido. | O YouTube agenda apenas publicações públicas; enviado em UTC RFC 3339 (`Z`). |
| Arquivo de metadados (`--meta`) | JSON/JSONC válido, no máximo **1 MB**, sem propriedades desconhecidas (vídeo: `ytup.schema.json`, playlist: `ytup-playlist.schema.json`). | Aberto por meio de `InputFileGuard`. Valide localmente com `ytup validate [--playlist]`. |

Erros interrompem o comando com código de saída `2`. Avisos são exibidos antes do resumo e não interrompem um envio, uma atualização ou um comando de playlist.

## Chamadas de API, escopos e cota diária

A cota da YouTube Data API é contabilizada **por projeto do Google Cloud**:

- **Bucket de `videos.insert`**: **100 chamadas/dia** por padrão (bucket separado desde junho de 2026). Incluir `localizations` em `videos.insert` não consome cota extra.
- **Bucket diário compartilhado**: **10.000 unidades/dia** para todos os demais métodos. O `ytup` exibe a estimativa exata de cota para as etapas planejadas no resumo e na saída `--json`.

| Chamada de API | Escopo usado | Cota |
| --- | --- | --- |
| `channels.list` | `youtube.readonly` ou `youtube.force-ssl` | 1 unidade (executada uma vez no login para armazenar em cache título e identificador do canal) |
| `videos.insert` | `youtube.upload` ou `youtube.force-ssl` | Bucket próprio: 1 de 100 chamadas/dia |
| `videos.list` | `youtube.readonly` ou `youtube.force-ssl` | 1 unidade |
| `videos.update` | `youtube.force-ssl` | 50 unidades |
| `thumbnails.set` | `youtube.upload` ou `youtube.force-ssl` | 50 unidades |
| `captions.list` | `youtube.force-ssl` | 50 unidades |
| `captions.insert` | `youtube.force-ssl` | 400 unidades |
| `captions.update` | `youtube.force-ssl` | 450 unidades |
| `playlists.list` | `youtube.readonly` ou `youtube.force-ssl` | 1 unidade (por página de até 50) |
| `playlists.insert` | `youtube.force-ssl` | 50 unidades |
| `playlists.update` | `youtube.force-ssl` | 50 unidades |
| `playlistItems.list` | `youtube.readonly` ou `youtube.force-ssl` | 1 unidade (por página de até 50) |
| `playlistItems.insert` | `youtube.force-ssl` | 50 unidades |
| `playlistItems.update` | `youtube.force-ssl` | 50 unidades |
| `playlistItems.delete` | `youtube.force-ssl` | 50 unidades |

## Particularidades da API do YouTube

- **Limite de descrição (caracteres vs. bytes UTF-8)**: a documentação mais antiga da YouTube Data API (até novembro de 2026) especificava 5.000 bytes, enquanto a referência atualizada em 3 de dezembro de 2026 informa 5.000 caracteres (alinhada à Ajuda do YouTube) sem registrar alteração de comportamento. Por isso, o `ytup` gera erro acima de 5.000 caracteres, avisa acima de 5.000 bytes UTF-8 e sugere encurtar para 5.000 bytes caso o YouTube retorne `invalidDescription`.
- **Filtragem silenciosa de tags**: o YouTube aplica o limite combinado de 500 caracteres antes da filtragem e, depois, descarta silenciosamente tags com mais de 100 caracteres, tags de um único caractere ASCII ou Latin-1 e duplicatas. O `ytup` avisa sobre esses casos previamente.
- **Limite e verificação de miniatura personalizada**: desde 14 de setembro de 2026, miniaturas personalizadas podem ter até 50 MB (2 MB para a categoria Movies) e exigem um canal verificado; o `ytup` acrescenta uma dica prática caso o YouTube rejeite a miniatura.
- **Limites de substituição de legendas**: `captions.update` impõe um limite de mídia de **20 MiB** (arquivos maiores de até 100 MiB falham com HTTP 503) e rejeita faixas de reconhecimento automático de fala (`ASR`) com HTTP 403. O `ytup update` impõe 20 MiB localmente e ignora faixas ASR.
- **Bloqueio de Testar e comparar títulos (*Title Test & Compare*)**: atualizar `snippet.title` falha com `UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE` enquanto um experimento de Testar e comparar títulos estiver ativo no YouTube Studio; o `ytup` traduz esse erro com uma dica prática.
- **Visibilidade agendada**: `status.publishAt` só é válido com `privacyStatus: private` e um carimbo de data/hora UTC no futuro.
- **Limpeza de campos ao atualizar playlists**: `playlists.update` sempre exige `snippet.title` e **limpa** `snippet.description`, `snippet.defaultLanguage` e `localizations` sempre que são omitidos (mesmo quando `localizations` é omitido de `part`). Por isso, `ytup playlist update` sempre lê primeiro a playlist atual no YouTube e reenvia os campos não alterados.
- **Tags de palavras-chave de playlist descontinuadas**: `playlists.snippet.tags` foi descontinuado e é ignorado pelo YouTube, portanto `ytup playlist` não aceita `--tags`.
- **Ordenação de itens de playlist (`--position` / `move`)**: definir ou alterar `snippet.position` em `playlistItems.insert`/`update` só funciona quando a opção **Ordenação** (*Ordering*) da playlist está definida como **Manual** no YouTube Studio. O `ytup playlist move` envia apenas `part=snippet` para preservar os valores existentes de `contentDetails.note`.
- **Playlists editáveis**: apenas playlists padrão do usuário (prefixo `PL`) e favoritos legados (prefixo `FL`) podem ser atualizados; playlists do sistema retornam `playlistOperationUnsupported`. `playlists.delete` é omitido intencionalmente do `ytup`.
- **Expiração de 7 dias do token em Teste**: enquanto a tela de consentimento OAuth do Google permanecer em **Teste**, o Google expira refresh tokens após 7 dias (`invalid_grant`). O `ytup` detecta isso e solicita que você execute `ytup auth login` novamente.

## Recursos sem suporte na YouTube Data API v3 pública

Os recursos a seguir não possuem endpoint público na YouTube Data API v3 (verificados na revisão de descoberta `20261218` e em `Google.Apis.YouTube.v3` 1.79.0.4355) e devem ser configurados no YouTube Studio para computador:

- Telas finais e cards
- Substituir o arquivo de mídia de um vídeo já enviado (`videos.update` não aceita mídia)
- Faixas de áudio dubladas (multilíngues)
- Miniaturas por idioma
- Tags por idioma
