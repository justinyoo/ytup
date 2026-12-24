# Metadatos JSON y esquema

Referencia de los formatos de metadatos JSON de vídeo y de lista de reproducción de `ytup`, autocompletado mediante esquema en VS Code, resolución de rutas y precedencia de combinación de valores.

## Ejemplo de archivo de metadatos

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

El repositorio incluye un ejemplo completo y funcional —con un vídeo de prueba de 10 segundos, descripciones en inglés y coreano, localización en coreano, miniatura y subtítulos— en [`samples/video.json`](../../../samples/video.json). Valida cualquier archivo localmente antes de subirlo:

```bash
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
```

## Campos del esquema

| Campo | Tipo | Descripción |
| --- | --- | --- |
| `$schema` | `string` | URL o ruta relativa opcional del JSON Schema para autocompletado y validación en el editor. |
| `video` | `string` | Ruta al archivo de vídeo. Es opcional en JSON si se proporciona mediante `--video` o pregunta interactiva; `ytup update` la ignora cuando se indica `--video-id`. |
| `title` | `string` | Título del vídeo (1–100 caracteres, sin `<` ni `>`). |
| `description` | `string` | Texto de descripción integrado (como máximo 5.000 caracteres, sin `<` ni `>`). Mutuamente excluyente con `descriptionFile`. |
| `descriptionFile` | `string` | Ruta a un archivo de descripción `.txt` o `.md` (como máximo 64 KB). Mutuamente excluyente con `description`. |
| `tags` | `string[]` | Lista de etiquetas (longitud combinada de YouTube de como máximo 500 caracteres). |
| `category` | `string` | ID numérico de categoría (como `"28"`) o nombre reconocido (como `"Science & Technology"`). |
| `language` | `string` | Código de idioma BCP-47 (como `"en"`, `"ko"`, `"en-US"`). Establece tanto `snippet.defaultLanguage` como `snippet.defaultAudioLanguage`. Obligatorio cuando se define `localizations`. |
| `localizations` | `object` | Mapa de códigos de idioma BCP-47 únicos a `{ "title": string, "description"?: string, "descriptionFile"?: string }`. Cada entrada exige `title` y `description` o `descriptionFile`. |
| `thumbnail` | `string` | Ruta a una miniatura personalizada `.jpg`, `.jpeg` o `.png`. |
| `captions` | `object[]` | Matriz de pistas de subtítulos `{ "lang": string, "file": string, "name"?: string }`. |
| `playlist` | `string` | ID de lista de reproducción o URL que contenga `list=`. |
| `selfDeclaredMadeForKids` | `boolean` | Establece `status.selfDeclaredMadeForKids`. Se omite si no se especifica. |
| `containsSyntheticMedia` | `boolean` | Establece `status.containsSyntheticMedia`. Se omite si no se especifica. |
| `embeddable` | `boolean` | Establece `status.embeddable`. Se omite si no se especifica. |
| `publicStatsViewable` | `boolean` | Establece `status.publicStatsViewable`. Se omite si no se especifica. |
| `license` | `string` | `"youtube"` o `"creativeCommon"`. Se omite si no se especifica. |
| `publish` | `object` | `{ "privacy"?: "private" \| "unlisted" \| "public", "at"?: string }`. Sin este campo, `upload` mantiene el vídeo como `private`. |

## Análisis y resolución de rutas

- **Comprobación estricta de propiedades**: las propiedades desconocidas producen un error (código de salida `2`), lo que detecta al instante erratas como `"titel"`.
- **Comentarios y comas finales**: se admiten comentarios JSONC (`//`, `/* ... */`) y comas finales.
- **Seguridad en claves de localización**: las claves duplicadas en `localizations` —incluidas las que solo difieren en mayúsculas/minúsculas— y las entradas `null` se rechazan al analizar el archivo en lugar de sobrescribir silenciosamente valores anteriores.
- **Resolución de rutas relativas**: las rutas relativas dentro de un archivo de metadatos JSON (`video`, `descriptionFile`, `localizations.<lang>.descriptionFile`, `thumbnail`, `captions[].file`) se resuelven respecto a la **carpeta que contiene el archivo JSON**. Las rutas relativas pasadas en la línea de comandos o introducidas en preguntas interactivas se resuelven respecto al **directorio de trabajo actual**.
- **Tamaño de archivo y seguridad**: los archivos de metadatos tienen un límite de 1 MB y se abren a través de [`InputFileGuard`](../architecture/security.md#archivos-de-entrada).

## Precedencia de combinación de valores

### Durante `ytup upload`

Los valores se combinan campo por campo exactamente en este orden:

**Opciones de CLI > metadatos JSON (`--meta`) > preguntas interactivas > valores predeterminados de subida del perfil (`ytup defaults`) > valores predeterminados integrados (`privacy: private`)**

- `description` y `descriptionFile` cuentan como un único campo: `--description` prevalece sobre un `descriptionFile` definido en el JSON o en los valores predeterminados del perfil (y viceversa).
- `localizations` se combina sin distinguir mayúsculas/minúsculas por idioma y, dentro de cada idioma, combina `title` y `description`/`descriptionFile` campo por campo; así, `--localized-title` sustituye el título de una entrada JSON conservando su `descriptionFile`.
- Las entradas de `--caption` sustituyen a las del JSON para el mismo idioma y conservan el resto de pistas.
- `--privacy` o `--publish-at` sustituye por completo toda la configuración de `publish` en lugar de mezclar `--privacy private` con una programación definida en el JSON.
- Todo campo opcional que quede sin definir en todas las fuentes se omite de la carga útil de la API para que YouTube aplique sus propios valores predeterminados.

### Durante `ytup update`

**Opciones de CLI > metadatos JSON (`--meta`) > valores actuales en YouTube** (o **selección interactiva de campos > valores actuales en YouTube** cuando no se pasan opciones de edición).

- Los valores predeterminados de subida del perfil (`ytup defaults`) **nunca** se aplican durante `ytup update`.
- Establecer `"description": ""` o `"tags": []` en `--meta` borra esos campos en YouTube.

### Durante `ytup playlist create` y `ytup playlist update`

- **`playlist create`**: **opciones de CLI > metadatos JSON (`--meta`) > preguntas interactivas > valores predeterminados integrados (`privacy: private`)**.
- **`playlist update`**: **opciones de CLI > metadatos JSON (`--meta`) > valores actuales en YouTube**. Establecer `"description": ""` o `"language": ""` en `--meta` borra esos campos en YouTube (borrar `language` solo se permite cuando no quedan localizaciones).
- `description`/`descriptionFile` y `localizations` siguen las mismas reglas de combinación campo por campo que `upload` y `update`. Los valores predeterminados de subida del perfil (`ytup defaults`) nunca se aplican a los comandos `ytup playlist`.

## Metadatos JSON de listas de reproducción (`--meta`)

Los comandos de listas de reproducción (`ytup playlist create` y `ytup playlist update`) usan un JSON Schema dedicado ([`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json)) adaptado a las reglas de listas de reproducción de YouTube (títulos de 150 caracteres, descripciones localizadas opcionales y sin el campo obsoleto `tags`):

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json",
  "title": "Sample Playlist",
  "descriptionFile": "description.md",
  "privacy": "private",
  "language": "en",
  "localizations": {
    "ko": {
      "title": "샘플 재생목록",
      "descriptionFile": "description-ko.md"
    }
  }
}
```

El repositorio incluye un ejemplo funcional en [`samples/playlist.json`](../../../samples/playlist.json). Valídalo y previsualízalo localmente sin contactar con YouTube:

```bash
ytup validate --playlist samples/playlist.json
ytup playlist create --meta samples/playlist.json --dry-run
```

| Campo | Tipo | Descripción |
| --- | --- | --- |
| `$schema` | `string` | URL o ruta relativa opcional del JSON Schema para autocompletado y validación en el editor. |
| `title` | `string` | Título de la lista de reproducción (1–150 caracteres, sin `<`, `>` ni `U+2028`). Obligatorio en `playlist create`. |
| `description` | `string` | Texto de descripción integrado (como máximo 5.000 caracteres, sin `<` ni `>`). Mutuamente excluyente con `descriptionFile`. Establece `""` en `playlist update` para borrarla. |
| `descriptionFile` | `string` | Ruta a un archivo de descripción `.txt` o `.md` (como máximo 64 KB), resuelta respecto a la carpeta del archivo JSON. Mutuamente excluyente con `description`. |
| `privacy` | `string` | `"private"` (predeterminado al crear), `"unlisted"` o `"public"`. |
| `language` | `string` | Código de idioma BCP-47 (`snippet.defaultLanguage`). Obligatorio cuando se define `localizations`. Establece `""` en `playlist update` para borrarlo cuando no queden localizaciones. |
| `localizations` | `object` | Mapa de códigos de idioma BCP-47 únicos a `{ "title": string, "description"?: string, "descriptionFile"?: string }`. Cada entrada exige `title`; `description` y `descriptionFile` son opcionales y mutuamente excluyentes. |

## Usar o generar el JSON Schema

Los esquemas se generan directamente a partir de los registros C# `VideoMetadata` y `PlaylistMetadata` mediante `System.Text.Json.Schema.JsonSchemaExporter` y están guardados en el repositorio como [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) y [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json) (las pruebas fallan si cualquiera de los dos archivos confirmados difiere de su modelo).

Para obtener autocompletado en el editor sin generar antes un archivo local, apunta `"$schema"` a las URL alojadas de la documentación (`https://justinyoo.github.io/ytup/schemas/ytup.schema.json` o `https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json`) o a las URL sin procesar de GitHub.

Para trabajar sin conexión o ajustar el esquema a tu versión exacta instalada de `ytup`, genera copias locales:

```bash
ytup schema --output ytup.schema.json
ytup schema --playlist --output ytup-playlist.schema.json
```
