# Comandos e opções

Referência completa da CLI para todos os comandos, opções, variáveis de ambiente e códigos de saída do `ytup`.

## Comandos

Selecione qualquer comando para ver suas opções dedicadas e comportamento. Flags compartilhadas (`--json`, `--dry-run`, `--no-input`, `--profile`, `--client-secret`) são documentadas uma única vez em [Opções comuns](#opções-comuns).

| Comando | Resumo |
| --- | --- |
| [`ytup auth init`](#ytup-auth-init) | Instala um arquivo `client_secret.json` OAuth de App para computador com permissões exclusivas para o proprietário. |
| [`ytup auth login`](#ytup-auth-login) | Faz login com o Google no navegador para um perfil. |
| [`ytup auth switch`](#ytup-auth-switch) | Altera o perfil ativo. |
| [`ytup auth list`](#ytup-auth-list) | Lista perfis, marcador do perfil ativo (`*`), contas, canais e padrões. |
| [`ytup auth status`](#ytup-auth-status) | Inspeciona o cliente OAuth, as permissões, o estado de login e os padrões de um perfil. |
| [`ytup auth logout`](#ytup-auth-logout) | Revoga o acesso no Google e exclui o(s) token(s) local(is), mantendo padrões e arquivos de cliente. |
| [`ytup auth remove`](#ytup-auth-remove) | Revoga e exclui permanentemente um perfil e sua pasta local. |
| [`ytup defaults [show]`](#ytup-defaults-show) | Exibe os padrões de envio configurados para um perfil. |
| [`ytup defaults set`](#ytup-defaults-set) | Define ou mescla padrões de envio validados por perfil. |
| [`ytup defaults clear`](#ytup-defaults-clear) | Limpa todos os padrões de envio ou campos selecionados de um perfil. |
| [`ytup upload`](#comando-upload) | Valida, envia como privado com retomada automática, anexa ativos e publica ou agenda. |
| [`ytup update`](#comando-update) | Lê os valores atuais no YouTube, exibe uma prévia do diff antes/depois e edita um vídeo enviado. |
| [`ytup playlist list`](#ytup-playlist-list) | Lista as playlists pertencentes ao canal conectado. |
| [`ytup playlist show`](#ytup-playlist-show) | Exibe metadados, localizações e, opcionalmente, os itens de vídeo de uma playlist. |
| [`ytup playlist create`](#ytup-playlist-create) | Cria uma nova playlist com título, descrição, privacidade, idioma e localizações. |
| [`ytup playlist update`](#ytup-playlist-update) | Lê os valores atuais da playlist, exibe uma prévia do diff e edita metadados ou localizações da playlist. |
| [`ytup playlist add`](#ytup-playlist-add) | Adiciona um ou mais vídeos a uma playlist (com posição baseada em 1 opcional). |
| [`ytup playlist remove`](#ytup-playlist-remove) | Remove um ou mais vídeos de uma playlist por ID do vídeo ou ID do item da playlist. |
| [`ytup playlist move`](#ytup-playlist-move) | Move um vídeo para uma nova posição baseada em 1 em uma playlist com ordenação manual. |
| [`ytup validate`](#comando-validate) | Valida localmente um arquivo JSON de metadados de vídeo ou de playlist contra o respectivo esquema e os limites do YouTube. |
| [`ytup schema`](#comando-schema) | Exibe ou grava o JSON Schema para arquivos de metadados de vídeo ou de playlist. |

## Opções comuns

| Opção | Aplica-se a | Observações |
| --- | --- | --- |
| `--help`, `-h`, `-?` | Todos os comandos | Exibe o uso do comando e encerra. |
| `--verbose` | Todos os comandos | Exibe logs detalhados de diagnóstico (tokens e segredos continuam ocultados). |
| `--version` | Raiz (`ytup`) | Exibe a versão instalada da CLI (`ytup --version`). |
| `--json` | Todos, exceto `schema` | Grava saída JSON legível por máquina em stdout. Consulte [Scripts e automação](../guides/automation.md#saída---json-legível-por-máquina). |
| `--dry-run` | Comandos de escrita | Exibe uma prévia das alterações sem gravar em `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`, `upload`, `update` e `playlist create`/`update`/`add`/`remove`/`move`. |
| `--no-input` | `auth init`, `auth remove`, `upload`, `update`, `playlist *` | Nunca exibe prompts nem abre o navegador; valores obrigatórios ou flags de confirmação ausentes encerram com código `2` ou `3`. |
| `--profile <name>` | Comandos com suporte a perfil | Perfil de destino (kebab-case) para `auth` (exceto `list`), `defaults`, `upload`, `update` e `playlist`; obrigatório em `auth switch` e `auth remove`. Sobrescreve [`YTUP_PROFILE`](#variáveis-de-ambiente). |
| `--client-secret <path>` | OAuth e `validate` | Caminho para `client_secret.json` de App para computador em `auth login`/`status`/`logout`/`remove`, `upload`, `update`, `playlist` e `validate`. Sobrescreve [`YTUP_CLIENT_SECRET`](#variáveis-de-ambiente) (`auth init` usa um argumento posicional). |

## Comandos `auth`

Gerencie arquivos de cliente OAuth de App para computador, logins do Google e perfis nomeados.

### `ytup auth init`

Uso: `ytup auth init [file]`

Instala o arquivo de cliente OAuth baixado em `~/.ytup/client_secret.json` (ou `~/.ytup/profiles/<name>/client_secret.json` com `--profile`), legível apenas por você, e exclui o download. Sem `[file]`, oferece o arquivo `client_secret*.json` mais recente da pasta Downloads ou corrige as permissões de um cliente já instalado.

| Opção | Observações |
| --- | --- |
| `[file]` | Caminho opcional para um arquivo JSON OAuth de App para computador baixado. |
| `--keep` | Mantém o arquivo de origem baixado em vez de excluí-lo após a instalação. |
| `--force` | Substitui um client ID instalado diferente sem pedir confirmação (exclui os logins locais afetados). |

**Opções comuns**: `--profile`, `--no-input`, `--dry-run`, `--json` (consulte [Opções comuns](#opções-comuns)).

### `ytup auth login`

Uso: `ytup auth login`

Faz login com o Google no navegador para um perfil. Solicita `youtube.force-ssl`, `openid` e `email` por padrão. Solicita um nome de perfil no primeiro login (padrão: `default`).

| Opção | Observações |
| --- | --- |
| `--switch` | Ativa este perfil imediatamente após o login. |
| `--upload-only` | Solicita os escopos de menor privilégio `youtube.upload` + `youtube.readonly` (envios privados, miniaturas e `update --dry-run` somente leitura sem legendas). |
| `--force` | Faz login novamente sem pedir confirmação quando o perfil já está conectado. |
| `--timeout <seconds>` | Sobrescreve o tempo limite de 5 minutos para login no navegador (`10` a `3600` segundos). |

**Opções comuns**: `--profile`, `--json`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup auth switch`

Uso: `ytup auth switch --profile <name>`

Define um perfil existente como o perfil ativo.

**Opções comuns**: `--profile` (obrigatória), `--json` (consulte [Opções comuns](#opções-comuns)).

### `ytup auth list`

Uso: `ytup auth list`

Lista os perfis existentes, marca o perfil ativo (`*`) e exibe status de login, conta do Google, canal do YouTube, origem do cliente OAuth e padrões configurados.

- **Opções comuns**: `--json` (consulte [Opções comuns](#opções-comuns)).

### `ytup auth status`

Uso: `ytup auth status`

Exibe o arquivo de segredo do cliente do perfil ativo (ou especificado), avisos de permissão, status de login, conta do Google, canal do YouTube, permissões concedidas e resumo dos padrões de envio. Valores de tokens nunca são exibidos.

- **Opções comuns**: `--profile`, `--json`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup auth logout`

Uso: `ytup auth logout`

Revoga o acesso no Google e exclui o token local de um perfil, ou de todos os perfis conectados com `--all`. Mantém os padrões de envio e os arquivos de cliente OAuth.

| Opção | Observações |
| --- | --- |
| `--all` | Encerra a sessão de todos os perfis conectados de uma vez (não pode ser combinado com `--profile`). |
| `--no-revoke` | Exclui apenas o(s) token(s) local(is) sem revogar a concessão no Google. |

**Opções comuns**: `--profile`, `--dry-run`, `--json`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup auth remove`

Uso: `ytup auth remove --profile <name>`

Remove permanentemente qualquer perfil (incluindo `default`): revoga e exclui seu token e exclui sua pasta local (padrões de envio, progresso salvo e eventual cliente OAuth específico do perfil). Se o perfil removido for o ativo, alterna para o primeiro perfil restante ou limpa a seleção ativa.

| Opção | Observações |
| --- | --- |
| `--profile <name>` | Obrigatória. Nome do perfil a ser removido. |
| `--force` | Ignora o prompt de confirmação. |
| `--no-revoke` | Exclui os arquivos locais sem revogar a concessão no Google. |

**Opções comuns**: `--no-input`, `--dry-run`, `--json`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

## Comandos `defaults`

Gerencie padrões de envio reutilizáveis por perfil (aplicados somente durante `ytup upload`, nunca em `ytup update`).

### `ytup defaults show`

Uso: `ytup defaults [show]`

Exibe os padrões de envio configurados para o perfil ativo ou especificado (`show` é opcional).

- **Opções comuns**: `--profile`, `--json` (consulte [Opções comuns](#opções-comuns)).

### `ytup defaults set`

Uso: `ytup defaults set [default options]`

Define ou mescla padrões de envio para um perfil (validados antes de salvar). Campos omitidos mantêm seus valores existentes; definir `--description` substitui um `--description-file` salvo e vice-versa.

- **Opções de campo aceitas**: `--description` (`-d`), `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable` e `--license` (mesmas regras de valor do [comando `upload`](#comando-upload)).
- **Opções comuns**: `--profile`, `--dry-run`, `--json` (consulte [Opções comuns](#opções-comuns)).

### `ytup defaults clear`

Uso: `ytup defaults clear [--all | <field flags>]`

Limpa todos os padrões de envio ou apenas os campos selecionados de um perfil.

| Opção | Observações |
| --- | --- |
| `--all` | Limpa todos os padrões de envio salvos para o perfil. |
| `<field flags>` | Uma ou mais flags de campo a limpar: `--description`, `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`. |

**Opções comuns**: `--profile`, `--dry-run`, `--json` (consulte [Opções comuns](#opções-comuns)).

## Comando `upload`

Uso: `ytup upload [options]`

Valida as entradas, exibe um resumo (com perfil, conta, canal, etapas e cota), envia como privado com retomada etapa por etapa, anexa miniatura, legendas e playlist e, por fim, publica ou agenda.

`--video` (`-v`) é uma opção nomeada em vez de um argumento posicional para que cada entrada seja explícita e um valor passado a `--tags` ou `--caption` nunca seja interpretado por engano como o caminho do vídeo. Para os campos correspondentes no JSON `--meta`, consulte [Metadados JSON e esquema](metadata-schema.md#campos-do-esquema).

| Opção | Observações |
| --- | --- |
| `--video`, `-v` `<file>` | Opcional na linha de comando; pode vir do JSON ou de um prompt. |
| `--meta`, `-m` `<file>` | Arquivo de metadados JSON. Caminhos relativos internos resolvem-se a partir da pasta dele. |
| `--title`, `-t` | De 1 a 100 caracteres, sem `<` nem `>`. |
| `--description`, `-d` | No máximo 5.000 caracteres, sem `<` nem `>`. |
| `--description-file` `<file>` | Arquivo de texto (`.txt`, `.md`) contendo a descrição (no máximo 64 KB). |
| `--tags` `<tags>` | Separadas por vírgula ou espaço; repetível. Substitui as tags do arquivo de metadados. |
| `--category` | ID da categoria (`"28"`) ou nome conhecido (`"Science & Technology"`). |
| `--language` | Código BCP-47 (como `ko` ou `en-US`). Define `snippet.defaultLanguage` e `snippet.defaultAudioLanguage`. Obrigatório quando `localizations` está definido. |
| `--localized-title` `<lang>=<title>` | Aceita múltiplos valores separados por espaço ou flags repetidas. De 1 a 100 caracteres, sem `<` nem `>`. Mescla com `--meta` por idioma. |
| `--localized-description` `<lang>=<text>` | Aceita múltiplos valores separados por espaço ou flags repetidas. De 1 a 5.000 caracteres, sem `<` nem `>`. Mescla com `--meta` por idioma; não combine com `--localized-description-file` para o mesmo idioma. |
| `--localized-description-file` `<lang>=<file>` | Aceita múltiplos valores separados por espaço ou flags repetidas. Arquivo de texto (`.txt`, `.md`) contendo a descrição localizada. Mescla com `--meta` por idioma; não combine com `--localized-description` para o mesmo idioma. |
| `--thumbnail` `<file>` | `.jpg`, `.jpeg` ou `.png`, no máximo 50 MB (2 MB para vídeos na categoria Movies). Requer um canal verificado. |
| `--caption` `<lang>=<file>` | Aceita múltiplos valores separados por espaço (`en=en.srt ko=ko.vtt`) ou flags repetidas. Substitui a faixa do arquivo de metadados para o mesmo idioma. |
| `--playlist` | ID da playlist ou URL de playlist contendo `list=`. |
| `--privacy` | `private` (padrão), `unlisted` ou `public`. Os envios são sempre privados até a última etapa. |
| `--publish-at` `<datetime>` | Data e hora ISO 8601, por exemplo `2028-01-15T09:00:00+09:00` (horário local se sem deslocamento). Agenda uma publicação pública. |
| `--made-for-kids` `<bool>` | `true` ou `false`. Não enviado, a menos que definido. |
| `--synthetic-media` `<bool>` | Declaração de conteúdo gerado por IA (`true` ou `false`). Não enviado, a menos que definido. |
| `--embeddable` `<bool>` | `true` ou `false`. Não enviado, a menos que definido. |
| `--public-stats-viewable` `<bool>` | `true` ou `false`. Não enviado, a menos que definido. |
| `--license` | `youtube` ou `creativeCommon`. Não enviado, a menos que definido. |
| `--yes`, `-y` | Ignora o prompt de confirmação. |
| `--restart` | Descarta o progresso salvo para este arquivo de vídeo (no perfil selecionado) e inicia um novo envio. |

**Opções comuns**: `--no-input`, `--dry-run` (valida e exibe o plano sem fazer login nem enviar), `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

## Comando `update`

Uso: `ytup update [options]`

Lê os valores atuais no YouTube, exibe um diff antes/depois e uma estimativa de cota e edita metadados, localizações, miniatura, legendas, playlists ou visibilidade de um vídeo enviado. Para os campos correspondentes no JSON `--meta`, consulte [Metadados JSON e esquema](metadata-schema.md#campos-do-esquema).

| Opção | Observações |
| --- | --- |
| `--video-id` `<id-or-url>` | ID simples de 11 caracteres de vídeo do YouTube ou URL (`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/` ou URL do YouTube Studio). |
| `--video`, `-v` `<file>` | Arquivo de vídeo local enviado anteriormente com o `ytup` no perfil selecionado; resolve o ID do vídeo a partir do progresso salvo. |
| `--meta`, `-m` `<file>` | Arquivo de metadados JSON. Caminhos relativos resolvem-se a partir da pasta dele. Opções da CLI sobrescrevem seus valores. |
| `--title`, `-t` | Novo título: de 1 a 100 caracteres, sem `<` nem `>`. |
| `--description`, `-d` | Nova descrição: no máximo 5.000 caracteres, sem `<` nem `>`. |
| `--description-file` `<file>` | Lê a nova descrição de um arquivo `.txt` ou `.md`. |
| `--clear-description` | Limpa a descrição existente. |
| `--tags` `<tags>` | Substitui as tags (separadas por vírgula ou espaço; repetível). |
| `--clear-tags` | Limpa todas as tags existentes. |
| `--category` | ID da categoria ou nome conhecido. |
| `--language` | Código de idioma BCP-47 padrão (`snippet.defaultLanguage` e `snippet.defaultAudioLanguage`). |
| `--localized-title` `<lang>=<title>` | Mescla um título localizado por idioma; repetível. |
| `--localized-description` `<lang>=<text>` | Mescla uma descrição localizada por idioma; repetível. |
| `--localized-description-file` `<lang>=<file>` | Lê uma descrição localizada de um arquivo `.txt` ou `.md`; repetível. |
| `--remove-localization` `<lang>` | Remove uma localização pelo código de idioma BCP-47; repetível. |
| `--thumbnail` `<file>` | Envia uma nova miniatura personalizada (`.jpg`, `.jpeg` ou `.png`; no máximo 50 MB, ou 2 MB para Movies). Requer um canal verificado. |
| `--force-thumbnail` | Reenvia a miniatura de `--meta` mesmo quando ela corresponde à impressão digital salva. |
| `--caption` `<lang>=<file>` | Adiciona uma faixa de legenda ou substitui uma faixa não ASR correspondente daquele idioma (no máximo 20 MiB ao substituir); repetível. |
| `--playlist` `<playlist>` | Adiciona o vídeo a uma ou mais playlists (ID ou URL; repetível; ignora se já estiver presente). |
| `--remove-playlist` `<playlist>` | Remove o vídeo de uma ou mais playlists (ID ou URL; repetível). |
| `--privacy` | `private`, `unlisted` ou `public`. Cancela um agendamento de publicação existente, a menos que `--publish-at` também seja definido. |
| `--publish-at` `<datetime>` | Agenda uma publicação pública futura (ISO 8601; horário local se sem deslocamento). |
| `--made-for-kids` `<bool>` | Declara se o vídeo é conteúdo para crianças (`true` ou `false`). |
| `--synthetic-media` `<bool>` | Declara conteúdo realista alterado ou sintético gerado por IA (`true` ou `false`). |
| `--embeddable` `<bool>` | Define se outros sites podem incorporar o vídeo (`true` ou `false`). |
| `--public-stats-viewable` `<bool>` | Define se estatísticas estendidas são visíveis publicamente (`true` ou `false`). |
| `--license` | `youtube` ou `creativeCommon`. |
| `--yes`, `-y` | Ignora o prompt de confirmação (obrigatória com `--no-input` ou `--json` para aplicar gravações reais). |

**Opções comuns**: `--no-input`, `--dry-run` (faz login com permissão de leitura para exibir o diff sem gravar), `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

## Comandos `playlist`

Liste, inspecione, crie e atualize playlists do YouTube e gerencie os itens de vídeo delas. A exclusão de playlists (`playlists.delete`) é omitida intencionalmente.

### `ytup playlist list`

Uso: `ytup playlist list [options]`

Lista as playlists pertencentes ao canal conectado (`playlists.list`, `youtube.readonly`, 1 unidade de cota por página de 50).

| Opção | Observações |
| --- | --- |
| `--privacy` | Filtra playlists por privacidade: `private`, `unlisted` ou `public`. |
| `--limit` `<count>` | Número máximo de playlists a retornar (`1` ou maior). |

**Opções comuns**: `--no-input`, `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup playlist show`

Uso: `ytup playlist show [options]`

Exibe metadados, localizações e, opcionalmente, os itens de vídeo de uma playlist (`playlists.list`, 1 unidade; `youtube.readonly`).

| Opção | Observações |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID da playlist, `youtube.com/playlist?list=<id>` ou `studio.youtube.com/playlist/<id>/videos`. Solicitado interativamente quando omitido. |
| `--items` | Inclui os itens de vídeo na playlist (`playlistItems.list`, 1 unidade por página de 50) com posições baseadas em 1 e IDs de item. |
| `--limit` `<count>` | Número máximo de itens a buscar (`1` ou maior; exige `--items`). |

**Opções comuns**: `--no-input`, `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup playlist create`

Uso: `ytup playlist create [options]`

Cria uma nova playlist (`playlists.insert`, 50 unidades de cota, `youtube.force-ssl`).

| Opção | Observações |
| --- | --- |
| `--meta`, `-m` `<file>` | Arquivo JSON de metadados de playlist (`ytup-playlist.schema.json`). Caminhos relativos internos resolvem-se a partir da pasta dele. Opções da CLI sobrescrevem seus valores. |
| `--title`, `-t` | Obrigatório (ou via `--meta` / prompt). De 1 a 150 caracteres, sem `<`, `>` nem `U+2028`. |
| `--description`, `-d` | No máximo 5.000 caracteres, sem `<` nem `>`. |
| `--description-file` `<file>` | Lê a descrição de um arquivo `.txt` ou `.md` (no máximo 64 KB). |
| `--privacy` | `private` (padrão), `unlisted` ou `public`. |
| `--language` | Código de idioma BCP-47 padrão (`snippet.defaultLanguage`). Obrigatório quando localizações estão definidas. |
| `--localized-title` `<lang>=<title>` | Título localizado (de 1 a 150 caracteres). Aceita múltiplos valores separados por espaço ou flags repetidas; mescla com `--meta` por idioma. |
| `--localized-description` `<lang>=<text>` | Descrição localizada opcional (no máximo 5.000 caracteres). Aceita múltiplos valores separados por espaço ou flags repetidas; mescla com `--meta` por idioma. |
| `--localized-description-file` `<lang>=<file>` | Lê uma descrição localizada de um arquivo `.txt` ou `.md`. Aceita múltiplos valores separados por espaço ou flags repetidas; mescla com `--meta` por idioma. |
| `--yes`, `-y` | Ignora o prompt de confirmação (obrigatória com `--no-input` ou `--json` para gravações reais). |

**Opções comuns**: `--no-input`, `--dry-run` (valida localmente e exibe o plano sem fazer login nem gravar), `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup playlist update`

Uso: `ytup playlist update [options]`

Lê os valores atuais no YouTube (`playlists.list`, 1 unidade, `youtube.readonly`), exibe uma prévia do diff antes/depois, preserva `description`, `defaultLanguage` e `localizations` não alterados e atualiza a playlist (`playlists.update`, 50 unidades, `youtube.force-ssl`).

| Opção | Observações |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID ou URL da playlist. Solicitado interativamente quando omitido. |
| `--meta`, `-m` `<file>` | Arquivo JSON de metadados de playlist (`ytup-playlist.schema.json`). Caminhos relativos resolvem-se a partir da pasta dele. Opções da CLI sobrescrevem seus valores; `"description": ""` ou `"language": ""` limpa esses campos. |
| `--title`, `-t` | Novo título: de 1 a 150 caracteres, sem `<`, `>` nem `U+2028`. |
| `--description`, `-d` | Nova descrição: no máximo 5.000 caracteres, sem `<` nem `>`. |
| `--description-file` `<file>` | Lê a nova descrição de um arquivo `.txt` ou `.md`. |
| `--clear-description` | Limpa a descrição existente. |
| `--privacy` | `private`, `unlisted` ou `public`. |
| `--language` | Código de idioma BCP-47 padrão (`snippet.defaultLanguage`). |
| `--clear-language` | Limpa o idioma padrão (permitido somente quando não restarem localizações). |
| `--localized-title` `<lang>=<title>` | Mescla um título localizado por idioma. Aceita múltiplos valores separados por espaço ou flags repetidas. |
| `--localized-description` `<lang>=<text>` | Mescla uma descrição localizada por idioma. Aceita múltiplos valores separados por espaço ou flags repetidas. |
| `--localized-description-file` `<lang>=<file>` | Lê uma descrição localizada de um arquivo `.txt` ou `.md`. Aceita múltiplos valores separados por espaço ou flags repetidas. |
| `--remove-localization` `<lang>` | Remove uma localização pelo código de idioma BCP-47. Aceita múltiplos valores separados por espaço ou flags repetidas. |
| `--yes`, `-y` | Ignora o prompt de confirmação (obrigatória com `--no-input` ou `--json` para gravações reais). |

**Opções comuns**: `--no-input`, `--dry-run` (lê com `youtube.readonly` e exibe o diff sem gravar), `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup playlist add`

Uso: `ytup playlist add [options]`

Inspeciona a playlist (`playlists.list` e `playlistItems.list`, `youtube.readonly`) e adiciona um ou mais vídeos (`playlistItems.insert`, 50 unidades por vídeo adicionado, `youtube.force-ssl`).

| Opção | Observações |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID ou URL da playlist de destino. Solicitado interativamente quando omitido. |
| `--video-id` `<id-or-url>` | Um ou mais IDs ou URLs de vídeo do YouTube. Aceita múltiplos valores separados por espaço ou flags repetidas; ignora vídeos que já estão na playlist, a menos que `--allow-duplicates` seja definido. |
| `--position` `<number>` | Posição de destino baseada em 1 opcional (`1` = primeiro vídeo). Requer ordenação Manual no YouTube Studio. Vários vídeos são inseridos sequencialmente a partir de `<number>`. |
| `--allow-duplicates` | Insere vídeos mesmo que já estejam na playlist. |
| `--yes`, `-y` | Ignora o prompt de confirmação (obrigatória com `--no-input` ou `--json` para gravações reais). |

**Opções comuns**: `--no-input`, `--dry-run` (lê com `youtube.readonly` e exibe uma prévia das adições sem gravar), `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup playlist remove`

Uso: `ytup playlist remove [options]`

Inspeciona a playlist (`playlists.list` e `playlistItems.list`, `youtube.readonly`) e desvincula um ou mais vídeos (`playlistItems.delete`, 50 unidades por item, `youtube.force-ssl`). Não exclui o vídeo nem a playlist.

| Opção | Observações |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID ou URL da playlist de destino. Solicitado interativamente quando omitido. |
| `--video-id` `<id-or-url>` | Um ou mais IDs ou URLs de vídeo a remover da playlist. Aceita múltiplos valores separados por espaço ou flags repetidas. |
| `--item-id` `<item-id>` | ID(s) específico(s) de item da playlist (obtidos em `playlist show --items`) a remover. Aceita múltiplos valores separados por espaço ou flags repetidas. |
| `--yes`, `-y` | Ignora o prompt de confirmação (obrigatória com `--no-input` ou `--json` para gravações reais). |

**Opções comuns**: `--no-input`, `--dry-run` (lê com `youtube.readonly` e exibe uma prévia das remoções sem gravar), `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

### `ytup playlist move`

Uso: `ytup playlist move [options]`

Lê os itens da playlist (`playlists.list` e `playlistItems.list`, `youtube.readonly`) e move um vídeo para uma nova posição baseada em 1 em uma playlist com ordenação manual (`playlistItems.update`, `part=snippet`, 50 unidades, `youtube.force-ssl`).

| Opção | Observações |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID ou URL da playlist de destino. Solicitado interativamente quando omitido. |
| `--video-id` `<id-or-url>` | ID ou URL do vídeo a mover. Não combine com `--item-id`. |
| `--item-id` `<item-id>` | ID específico de item da playlist (obtido em `playlist show --items`) a mover. Obrigatório quando o mesmo vídeo aparece várias vezes na playlist. |
| `--position` `<number>` | Posição de destino baseada em 1 (`1` = primeiro vídeo). Requer ordenação Manual no YouTube Studio. |
| `--yes`, `-y` | Ignora o prompt de confirmação (obrigatória com `--no-input` ou `--json` para gravações reais). |

**Opções comuns**: `--no-input`, `--dry-run` (lê com `youtube.readonly` e exibe uma prévia da alteração de posição sem gravar), `--json`, `--profile`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

## Comando `validate`

Uso: `ytup validate [--playlist] <meta.json>`

Verifica um arquivo de metadados de vídeo ou de playlist localmente contra o respectivo esquema e os limites do YouTube, sem fazer login nem chamar o YouTube.

| Argumento / Opção | Observações |
| --- | --- |
| `<meta.json>` | Caminho obrigatório para o arquivo de metadados JSON a validar. |
| `--playlist` | Valida contra o esquema de playlist (`ytup-playlist.schema.json`) e os limites de playlist em vez dos metadados de vídeo. |

**Opções comuns**: `--json`, `--client-secret` (consulte [Opções comuns](#opções-comuns)).

## Comando `schema`

Uso: `ytup schema [--playlist] [--output <file>]`

Exibe o JSON Schema para arquivos de metadados de vídeo ou de playlist em stdout ou grava o conteúdo em um arquivo.

| Opção | Observações |
| --- | --- |
| `--playlist` | Gera o esquema de metadados de playlist (`ytup-playlist.schema.json`) em vez do esquema de metadados de vídeo. |
| `--output`, `-o` `<file>` | Grava o esquema gerado em `<file>` em vez de exibi-lo em stdout. |

**Opções comuns**: `--help`, `--verbose` (não aceita `--json` nem `--dry-run`; consulte [Opções comuns](#opções-comuns)).

## Variáveis de ambiente

| Variável | Substituição via CLI | Finalidade |
| --- | --- | --- |
| `YTUP_HOME` | — | Caminho absoluto que sobrescreve a pasta de configurações padrão `~/.ytup` (`%USERPROFILE%/.ytup` no Windows). |
| `YTUP_PROFILE` | [`--profile`](#opções-comuns) | Sobrescreve o perfil ativo salvo em `config.json`. |
| `YTUP_CLIENT_SECRET` | [`--client-secret`](#opções-comuns) | Sobrescreve os arquivos `client_secret.json` instalados por perfil e compartilhados. |

## Códigos de saída

| Código de saída | Significado |
| --- | --- |
| `0` | Sucesso, incluindo `--dry-run`, "já enviado" e "nada a alterar". |
| `1` | Falha no envio, atualização ou chamada de API, ou você recusou a confirmação. |
| `2` | Metadados ou opções inválidos, valor obrigatório ausente ou `--yes`/`--force` ausente sem prompts. |
| `3` | Login necessário ou com falha. |
| `130` | Cancelado com Ctrl+C / SIGTERM. |

## Ordenação de opções

`--help` lista comandos e opções na ordem das tarefas, e não em ordem alfabética (seguindo [clig.dev](https://clig.dev/#help) e as convenções do `dotnet`; o System.CommandLine preserva a ordem de declaração):

1. Argumentos posicionais (exibidos em seção própria).
2. Opções principais, na ordem do arquivo de metadados (destino/meta, detalhes, localizações, anexos, visibilidade).
3. Opções de detalhe normalmente omitidas (declarações de status, como `--made-for-kids`).
4. Controles de execução (`--no-input`, `--yes`, `--dry-run`, `--restart`, `--force`, `--json`).
5. Substituições de configuração (`--profile`, `--client-secret`).
6. Opções comuns adicionadas automaticamente (`--help`, `-h`, `-?`, `--version` na raiz, `--verbose`).

Os comandos de nível superior são listados na ordem de uso: `auth`, `defaults`, `upload`, `update`, `playlist` e, em seguida, os utilitários `validate` e `schema`.
