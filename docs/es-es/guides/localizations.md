# Títulos y descripciones localizados

Publica títulos y descripciones multilingües en una sola subida con `localizations`, y combina o elimina idiomas más adelante con `ytup update`.

## Idioma predeterminado obligatorio

YouTube exige definir el idioma principal del vídeo (`language`) siempre que `localizations` no esté vacío. `language` establece tanto `snippet.defaultLanguage` como `snippet.defaultAudioLanguage` mediante un código BCP-47 como `en`, `ko` o `en-US`.

- Puedes proporcionar `language` mediante `--language`, `"language"` en el JSON de `--meta` o `ytup defaults set --language <code>`.
- Omitir `language` cuando se ha definido `localizations` produce una **advertencia** en `ytup validate` (porque `--language` o los valores predeterminados del perfil pueden suministrarlo más adelante) y un **error** en `ytup upload`.
- Cada clave dentro de `localizations` debe ser un código de idioma BCP-47 único (comparado sin distinguir mayúsculas y minúsculas) y distinto de `language`.

## Redactar localizaciones en JSON

Añade un objeto `localizations` a tu archivo de metadatos. Cada entrada de idioma requiere `title` (1–100 caracteres) y `description` o `descriptionFile` (no ambos; 1–5.000 caracteres, no vacío):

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

- Las rutas relativas de `descriptionFile` se resuelven respecto a la carpeta que contiene el archivo JSON.
- Las claves de idioma duplicadas (incluidas las que solo difieren en mayúsculas/minúsculas, como `ko` y `KO`) y las entradas `null` se rechazan durante el análisis.
- `localizations` se envía en la misma solicitud `videos.insert` de subida y consume **0 unidades de cuota adicionales**.

## Pasar localizaciones en la línea de comandos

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

- `--localized-title`, `--localized-description` y `--localized-description-file` pueden repetirse o recibir varios pares `lang=value` separados por espacios.
- Las opciones de CLI se combinan con el JSON de `--meta` por idioma (sin distinguir mayúsculas/minúsculas) y, dentro de cada idioma, campo por campo; así, `--localized-title "ko=..."` sustituye el título coreano de una entrada JSON conservando su `descriptionFile`.
- No combines `--localized-description` y `--localized-description-file` para el mismo idioma en un mismo comando.

## Actualizar o eliminar localizaciones en vídeos ya subidos

Usa `ytup update` para añadir, editar o eliminar idiomas sin afectar a los demás.

Actualiza solo el título en coreano (conserva la descripción en coreano y el resto de idiomas):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

Añade un idioma nuevo (requiere tanto título como descripción):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ja=新しいタイトル" \
  --localized-description-file ja=description-ja.md
```

Elimina un idioma (incluida la eliminación de la última localización distinta del idioma principal):

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

`ytup` combina las ediciones sobre las localizaciones actuales del vídeo en YouTube devueltas por `videos.list`. Al eliminar la última localización distinta del idioma principal, `ytup` envía un mapa que contiene únicamente la entrada del idioma predeterminado para que YouTube borre el idioma eliminado en lugar de ignorar un mapa vacío `{}`.

## Localizaciones de listas de reproducción

`ytup playlist create` y `ytup playlist update` admiten las mismas opciones `--language`, `--localized-title`, `--localized-description` y `--localized-description-file` (así como los campos JSON correspondientes mediante `--meta`), y `ytup playlist update` también admite `--remove-localization`:

- Los títulos de listas de reproducción (predeterminado y localizados) admiten **de 1 a 150 caracteres** sin `<`, `>` ni el separador de línea Unicode (`U+2028`).
- Las descripciones localizadas de listas de reproducción son **opcionales** (si se omiten, se guarda una descripción vacía).
- `ytup playlist update` siempre lee primero la lista de reproducción actual en YouTube y conserva las localizaciones no modificadas para que editar otro campo nunca borre las traducciones existentes. Consulta [Gestionar listas de reproducción](playlists.md).

## Reglas de validación y limitaciones de la API de YouTube

- **Descripciones multibyte**: la documentación actual de YouTube especifica un límite de 5.000 caracteres, mientras que la documentación anterior de la API indicaba 5.000 bytes UTF-8 (~1.666 caracteres coreanos, japoneses o chinos). `ytup` produce un error por encima de 5.000 caracteres y una advertencia por encima de 5.000 bytes UTF-8 tanto en la descripción predeterminada como en las localizadas.
- **Sin `<` ni `>`**: los corchetes angulares no están permitidos en títulos ni descripciones localizados.
- **Qué no admite la YouTube Data API v3**: las pistas de audio dobladas (multilingües), las miniaturas por idioma y las etiquetas por idioma carecen de endpoints públicos en la YouTube Data API v3 y deben configurarse en la versión de escritorio de YouTube Studio.

Consulta [Límites y cuota de la API de YouTube](../reference/limits-and-quota.md) para ver todos los límites.
