# Títulos e descrições localizados

Publique títulos e descrições multilíngues em um único envio com `localizations`, e mescle ou remova idiomas posteriormente com `ytup update`.

## Idioma padrão obrigatório

O YouTube exige que o idioma principal do vídeo (`language`) esteja definido sempre que `localizations` não estiver vazio. `language` define tanto `snippet.defaultLanguage` quanto `snippet.defaultAudioLanguage` usando um código BCP-47, como `en`, `ko` ou `en-US`.

- Você pode fornecer `language` via `--language`, `"language"` no JSON de `--meta` ou `ytup defaults set --language <code>`.
- Omitir `language` quando `localizations` está definido gera um **aviso** em `ytup validate` (porque `--language` ou os padrões do perfil podem fornecê-lo depois) e um **erro** em `ytup upload`.
- Cada chave em `localizations` deve ser um código de idioma BCP-47 exclusivo (comparado sem diferenciar maiúsculas de minúsculas) e diferente de `language`.

## Criar localizações em JSON

Adicione um mapa `localizations` ao arquivo de metadados. Cada entrada de idioma exige `title` (1–100 caracteres) e `description` ou `descriptionFile` (não ambos; 1–5.000 caracteres, não vazio):

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    },
    "ja": {
      "title": ".NET で AI アプリを構築する",
      "description": ".NET と YouTube Data API を使ったデモ動画です。"
    }
  }
}
```

- Caminhos relativos em `descriptionFile` são resolvidos em relação à pasta que contém o arquivo JSON.
- Chaves de idioma duplicadas (incluindo chaves que diferem apenas em maiúsculas/minúsculas, como `ko` e `KO`) e entradas `null` são rejeitadas durante o parsing.
- As `localizations` são enviadas na mesma requisição `videos.insert` do envio e consomem **0 unidades extras de cota**.

## Passar localizações na linha de comando

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-title "ja=.NET で AI アプリを構築する" \
  --localized-description-file ko=description-ko.md \
  --localized-description "ja=.NET を使った AI アプリのデモです。"
```

- `--localized-title`, `--localized-description` e `--localized-description-file` podem ser repetidos ou receber múltiplos pares `lang=value` separados por espaço.
- As flags da CLI são mescladas com o JSON de `--meta` por idioma (sem diferenciar maiúsculas de minúsculas) e, dentro de cada idioma, campo a campo — assim `--localized-title "ko=..."` sobrescreve o título em coreano de uma entrada JSON enquanto mantém seu `descriptionFile`.
- Não combine `--localized-description` e `--localized-description-file` para o mesmo idioma em um único comando.

## Atualizar ou remover localizações em vídeos enviados

Use `ytup update` para adicionar, editar ou remover idiomas sem alterar os demais.

Atualize apenas o título em coreano (mantém a descrição em coreano existente e os outros idiomas):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

Adicione um novo idioma (exige título e descrição):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ja=新しいタイトル" \
  --localized-description-file ja=description-ja.md
```

Remova um idioma (incluindo limpar a última localização não padrão):

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

O `ytup` mescla as edições nas localizações atuais do vídeo no YouTube retornadas por `videos.list`. Ao remover a última localização não padrão, o `ytup` envia um mapa contendo apenas a entrada do idioma padrão para que o YouTube limpe o idioma removido em vez de ignorar um mapa `{}` vazio.

## Localizações de playlists

`ytup playlist create` e `ytup playlist update` aceitam as mesmas opções `--language`, `--localized-title`, `--localized-description` e `--localized-description-file` (além dos campos JSON correspondentes via `--meta`), e `ytup playlist update` também aceita `--remove-localization`:

- Títulos de playlist (padrão e localizados) permitem **de 1 a 150 caracteres**, sem `<`, `>` nem separador de linha Unicode (`U+2028`).
- Descrições localizadas de playlist são **opcionais** (omitir o campo armazena uma descrição vazia).
- `ytup playlist update` sempre lê primeiro a playlist atual no YouTube e preserva localizações não alteradas para que editar outro campo nunca apague traduções existentes. Consulte [Gerenciar playlists](playlists.md).

## Regras de validação e limitações da API do YouTube

- **Descrições multibyte**: a documentação atual do YouTube especifica um limite de 5.000 caracteres, enquanto a documentação anterior da API mencionava 5.000 bytes UTF-8 (~1.666 caracteres coreanos, japoneses ou chineses). O `ytup` gera erro acima de 5.000 caracteres e aviso acima de 5.000 bytes UTF-8 tanto na descrição padrão quanto nas descrições localizadas.
- **Sem `<` nem `>`**: colchetes angulares não são permitidos em títulos nem em descrições localizados.
- **O que a YouTube Data API v3 não suporta**: faixas de áudio dubladas (multilíngues), miniaturas por idioma e tags por idioma não têm endpoints públicos na YouTube Data API v3 e devem ser configurados no YouTube Studio para computador.

Consulte [Limites e cota da YouTube API](../reference/limits-and-quota.md) para todos os limites.
