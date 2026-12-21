# Metadados JSON e esquema

Referência do formato de metadados JSON do `ytup`, preenchimento automático por esquema no VS Code, resolução de caminhos e precedência de mesclagem de valores.

## Exemplo de arquivo de metadados

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "video": "demo.mp4",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    }
  },
  "thumbnail": "thumb.png",
  "captions": [
    { "lang": "en", "file": "en.srt", "name": "English" }
  ],
  "playlist": "PL...",
  "selfDeclaredMadeForKids": false,
  "containsSyntheticMedia": false,
  "publish": {
    "privacy": "public",
    "at": "2028-01-15T09:00:00+09:00"
  }
}
```

Um exemplo funcional completo — incluindo um vídeo de teste de 10 segundos, descrições em inglês e coreano, localização em coreano, miniatura e legendas — está versionado em [`samples/video.json`](../../../samples/video.json). Valide qualquer arquivo localmente antes de enviar:

```bash
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
```

## Campos do esquema

| Campo | Tipo | Descrição |
| --- | --- | --- |
| `$schema` | `string` | URL ou caminho relativo opcional do JSON Schema para preenchimento automático e validação no editor. |
| `video` | `string` | Caminho para o arquivo de vídeo. Opcional no JSON se fornecido via `--video` ou prompt; ignorado por `ytup update` quando `--video-id` é informado. |
| `title` | `string` | Título do vídeo (1–100 caracteres, sem `<` nem `>`). |
| `description` | `string` | Texto de descrição inline (no máximo 5.000 caracteres, sem `<` nem `>`). Mutuamente exclusivo com `descriptionFile`. |
| `descriptionFile` | `string` | Caminho para um arquivo de descrição `.txt` ou `.md` (no máximo 64 KB). Mutuamente exclusivo com `description`. |
| `tags` | `string[]` | Lista de tags (comprimento combinado no YouTube de no máximo 500 caracteres). |
| `category` | `string` | ID numérico da categoria (como `"28"`) ou nome conhecido (como `"Science & Technology"`). |
| `language` | `string` | Código de idioma BCP-47 (como `"en"`, `"ko"`, `"en-US"`). Define `snippet.defaultLanguage` e `snippet.defaultAudioLanguage`. Obrigatório quando `localizations` está definido. |
| `localizations` | `object` | Mapa de códigos de idioma BCP-47 exclusivos para `{ "title": string, "description"?: string, "descriptionFile"?: string }`. Cada entrada exige `title` e `description` ou `descriptionFile`. |
| `thumbnail` | `string` | Caminho para uma miniatura personalizada `.jpg`, `.jpeg` ou `.png`. |
| `captions` | `object[]` | Array de faixas de legenda `{ "lang": string, "file": string, "name"?: string }`. |
| `playlist` | `string` | ID da playlist ou URL contendo `list=`. |
| `selfDeclaredMadeForKids` | `boolean` | Define `status.selfDeclaredMadeForKids`. Omitido, a menos que definido. |
| `containsSyntheticMedia` | `boolean` | Define `status.containsSyntheticMedia`. Omitido, a menos que definido. |
| `embeddable` | `boolean` | Define `status.embeddable`. Omitido, a menos que definido. |
| `publicStatsViewable` | `boolean` | Define `status.publicStatsViewable`. Omitido, a menos que definido. |
| `license` | `string` | `"youtube"` ou `"creativeCommon"`. Omitido, a menos que definido. |
| `publish` | `object` | `{ "privacy"?: "private" \| "unlisted" \| "public", "at"?: string }`. Sem este campo, `upload` mantém o vídeo como `private`. |

## Parsing e resolução de caminhos

- **Verificação estrita de propriedades**: propriedades desconhecidas geram erro (código de saída `2`), detectando imediatamente erros de digitação como `"titel"`.
- **Comentários e vírgulas finais**: comentários JSONC (`//`, `/* ... */`) e vírgulas finais (*trailing commas*) são aceitos.
- **Segurança das chaves de localização**: chaves duplicadas em `localizations` — incluindo chaves que diferem apenas em maiúsculas/minúsculas — e entradas `null` são rejeitadas durante o parsing em vez de sobrescrever silenciosamente valores anteriores.
- **Resolução de caminhos relativos**: caminhos relativos dentro de um arquivo de metadados JSON (`video`, `descriptionFile`, `localizations.<lang>.descriptionFile`, `thumbnail`, `captions[].file`) resolvem-se a partir da **pasta que contém o arquivo JSON**. Caminhos relativos passados na linha de comando ou informados em prompts resolvem-se a partir do **diretório de trabalho atual**.
- **Tamanho do arquivo e segurança**: arquivos de metadados são limitados a 1 MB e abertos por meio de [`InputFileGuard`](../architecture/security.md#arquivos-de-entrada).

## Precedência de mesclagem de valores

### Durante `ytup upload`

Os valores são mesclados campo a campo nesta ordem exata:

**Opções da CLI > metadados JSON (`--meta`) > prompts interativos > padrões de envio do perfil (`ytup defaults`) > padrões internos (`privacy: private`)**

- `description` e `descriptionFile` contam como um único campo: `--description` sobrescreve um `descriptionFile` do JSON ou dos padrões do perfil (e vice-versa).
- `localizations` é mesclado por idioma sem diferenciar maiúsculas de minúsculas e, dentro de cada idioma, mescla `title` e `description`/`descriptionFile` campo a campo — assim `--localized-title` sobrescreve o título de uma entrada JSON mantendo seu `descriptionFile`.
- Entradas de `--caption` substituem entradas do JSON para o mesmo idioma e mantêm todas as demais faixas.
- `--privacy` ou `--publish-at` substitui toda a configuração `publish` em bloco, em vez de misturar `--privacy private` com um agendamento do JSON.
- Todo campo opcional deixado sem valor em todas as origens é omitido do payload da API para que o YouTube aplique seus próprios padrões.

### Durante `ytup update`

**Opções da CLI > metadados JSON (`--meta`) > valores atuais no YouTube** (ou **seleção interativa de campos > valores atuais no YouTube** quando nenhuma flag de edição é passada).

- Os padrões de envio do perfil (`ytup defaults`) **nunca** são aplicados durante `ytup update`.
- Definir `"description": ""` ou `"tags": []` em `--meta` limpa esses campos no YouTube.

## Usar ou gerar o JSON Schema

O esquema é gerado diretamente a partir do record C# `VideoMetadata` via `System.Text.Json.Schema.JsonSchemaExporter` e versionado em [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) (um teste falha se o arquivo versionado divergir do modelo).

Para obter preenchimento automático no editor sem gerar um arquivo local primeiro, aponte `"$schema"` para a URL hospedada da documentação (`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`) ou para a URL raw do GitHub (`https://raw.githubusercontent.com/justinyoo/ytup/main/schemas/ytup.schema.json`).

Para edição offline ou para corresponder exatamente à versão instalada do `ytup`, gere uma cópia local e aponte `"$schema"` para `"./ytup.schema.json"`:

```bash
ytup schema --output ytup.schema.json
```
