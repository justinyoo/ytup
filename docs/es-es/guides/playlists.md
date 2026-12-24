# Gestionar listas de reproducción

Enumera, inspecciona, crea y actualiza listas de reproducción de YouTube —o consulta, añade, retira y reordena sus vídeos— desde el terminal. Cada operación de escritura previsualiza un diff antes/después y una estimación de cuota, y utiliza ámbitos OAuth de mínimo privilegio.

> [!NOTE]
> `ytup` **no** incluye intencionadamente la eliminación de listas de reproducción (`playlists.delete`). Al igual que ocurre con `upload` y `update`, la eliminación destructiva permanece en YouTube Studio. (`ytup playlist remove` únicamente retira una entrada de vídeo de una lista de reproducción y nunca elimina el vídeo ni la lista.)

## Listar e inspeccionar listas de reproducción

Enumera las listas de reproducción pertenecientes al canal con sesión iniciada (`youtube.readonly`, 1 unidad de cuota por página de 50):

```bash
ytup playlist list
ytup playlist list --privacy public --limit 10
ytup playlist list --json
```

Inspecciona los metadatos, las localizaciones y los elementos de vídeo de una lista de reproducción mediante su ID, una URL `youtube.com/playlist?list=...` o una URL de YouTube Studio (`--limit` requiere `--items`):

```bash
ytup playlist show --playlist-id PL1234567890abcd

ytup playlist show \
  --playlist-id https://www.youtube.com/playlist?list=PL1234567890abcd \
  --items \
  --limit 25
```

Cada fila muestra su **posición basada en 1** (`#`), el título, el ID de vídeo, la privacidad y el ID de elemento de la lista (`Item ID`, útil para distinguir entradas duplicadas con `playlist remove --item-id` o `playlist move --item-id`).

## Crear una lista de reproducción

Crea una lista de reproducción de forma interactiva con preguntas guiadas para el título, una descripción opcional, la privacidad y localizaciones opcionales:

```bash
ytup playlist create
```

O bien pasa las opciones directamente y realiza primero una vista previa local con `--dry-run` (cero llamadas de red y cero escrituras en `~/.ytup`):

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

Omite `--dry-run` para confirmar de forma interactiva, o sustitúyelo por `--yes` para omitir la confirmación (`--yes` es obligatorio con `--no-input` o `--json`). Crear una lista de reproducción llama a `playlists.insert` (50 unidades, `youtube.force-ssl`). Si omites `--privacy`, el valor predeterminado es `private`.

También puedes guardar los metadatos de la lista de reproducción en un archivo JSON validado por esquema (consulta [`samples/playlist.json`](../../../samples/playlist.json) y [Metadatos JSON y esquema](../reference/metadata-schema.md#metadatos-json-de-listas-de-reproducción---meta)) y pasar `--meta` a `playlist create` o `playlist update`. Las opciones de CLI prevalecen sobre los valores del JSON:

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

## Actualizar los metadatos de una lista de reproducción

`ytup playlist update` lee el estado actual de la lista de reproducción (`playlists.list`, 1 unidad, `youtube.readonly`), muestra un diff antes/después y aplica los cambios en una única llamada a `playlists.update` (50 unidades, `youtube.force-ssl`):

```bash
# Previsualiza los cambios sin escribir
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --title ".NET Deep Dives (2026)" \
  --privacy public \
  --dry-run

# Editor interactivo con selección de campos
ytup playlist update --playlist-id PL1234567890abcd
```

Borra campos opcionales (`--clear-description`, o `--clear-language` cuando no queden localizaciones) o combina y elimina localizaciones:

```bash
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --clear-description

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --localized-title "ja=.NET ディープダイブ" \
  --remove-localization ko
```

- **Los campos no modificados se conservan automáticamente**: `playlists.update` de YouTube borra `description`, `defaultLanguage` y `localizations` siempre que se omiten de la solicitud (incluso si `localizations` se omite de `part`). `ytup` siempre lee primero la lista de reproducción actual en YouTube y vuelve a enviar los campos no modificados para que editar un título o la privacidad nunca elimine las descripciones ni las traducciones existentes.
- **Detección de ausencia de cambios**: si los valores solicitados ya coinciden con los de YouTube, `ytup` sale con el código `0` sin consumir cuota de escritura.
- **Aviso de canal no coincidente**: si la lista de reproducción pertenece a un canal distinto al del perfil activo, `ytup` muestra una advertencia (y establece `channelMismatch: true` en `--json`) antes de intentar escribir.

## Gestionar vídeos dentro de una lista de reproducción

Los valores personalizados de `--position` en `add` y `move` están **basados en 1** (`1` = primer vídeo) y solo surten efecto cuando la **Ordenación** de la lista de reproducción está configurada como **Manual** en YouTube Studio.

Añade uno o más vídeos (`playlistItems.insert`, 50 unidades por cada vídeo añadido). Los vídeos que ya están en la lista de reproducción se omiten de forma predeterminada; pasa `--allow-duplicates` para insertar otra copia. Cuando se pasa `--position` con varios vídeos, estos se insertan de forma secuencial a partir de esa posición:

```bash
ytup playlist add \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ https://youtu.be/abcDEF123_- \
  --position 1 \
  --dry-run
```

Retira vídeos mediante `--video-id` (retira todas las apariciones de ese vídeo en la lista de reproducción) o mediante un `--item-id` concreto obtenido con `playlist show --items`:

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

Mueve un vídeo a una nueva posición **basada en 1** (`playlistItems.update`, 50 unidades; envía únicamente `part=snippet` para conservar cualquier nota existente del elemento):

```bash
ytup playlist move \
  --playlist-id PL1234567890abcd \
  --video-id abcDEF123_- \
  --position 1 \
  --dry-run
```

Si el mismo vídeo aparece varias veces en la lista de reproducción, `playlist move` enumera las posiciones y los ID de elemento coincidentes y te pide que pases `--item-id <id>`.

## Restricciones clave

- **Posiciones basadas en 1**: `playlist show --items`, `playlist add --position` y `playlist move --position` utilizan posiciones basadas en 1 (`1` = primer vídeo). `ytup` las convierte internamente a la posición basada en 0 de `snippet.position` en YouTube.
- **Ordenación manual obligatoria para las posiciones**: YouTube solo aplica `--position` en `add` y `move` cuando la **Ordenación** de la lista de reproducción está configurada como **Manual** en YouTube Studio.
- **Límite del título de la lista de reproducción**: de 1 a **150 caracteres** (frente a 100 en los vídeos), sin `<`, `>` ni el separador de línea Unicode (`U+2028`).
- **Etiquetas de palabras clave en listas de reproducción**: están obsoletas y la YouTube Data API v3 ya no las admite, por lo que `ytup` no ofrece la opción `--tags` en `playlist`.
- **Solo listas de reproducción estándar de usuario**: YouTube solo permite `playlists.update` en listas de reproducción estándar de usuario (prefijo `PL`) y en listas de favoritos heredadas (prefijo `FL`); actualizar listas del sistema o retirar elementos de ellas falla con `playlistOperationUnsupported`.

Consulta [Comandos y opciones](../reference/commands.md#comandos-playlist) para ver todos los subcomandos y opciones de `playlist`, y [Límites y cuota de la API de YouTube](../reference/limits-and-quota.md) para consultar las reglas de validación y los costes de cuota.
