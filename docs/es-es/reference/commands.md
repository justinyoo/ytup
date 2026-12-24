# Comandos y opciones

Referencia completa de la CLI para cada comando, opción, variable de entorno y código de salida de `ytup`.

## Comandos

Selecciona cualquier comando para consultar sus opciones específicas y su comportamiento. Las opciones compartidas (`--json`, `--dry-run`, `--no-input`, `--profile`, `--client-secret`) se documentan una sola vez en [Opciones comunes](#opciones-comunes).

| Comando | Resumen |
| --- | --- |
| [`ytup auth init`](#ytup-auth-init) | Instala un archivo OAuth `client_secret.json` de aplicación de escritorio con permisos exclusivos para el propietario. |
| [`ytup auth login`](#ytup-auth-login) | Inicia sesión con Google en el navegador para un perfil. |
| [`ytup auth switch`](#ytup-auth-switch) | Cambia el perfil activo. |
| [`ytup auth list`](#ytup-auth-list) | Lista los perfiles, el indicador de activo (`*`), las cuentas, los canales y los valores predeterminados. |
| [`ytup auth status`](#ytup-auth-status) | Inspecciona el cliente OAuth, los permisos, el estado de inicio de sesión y los valores predeterminados de un perfil. |
| [`ytup auth logout`](#ytup-auth-logout) | Revoca el acceso en Google y elimina los tokens locales, conservando los valores predeterminados y los archivos de cliente. |
| [`ytup auth remove`](#ytup-auth-remove) | Revoca y elimina de forma permanente un perfil y su carpeta local. |
| [`ytup defaults [show]`](#ytup-defaults-show) | Muestra los valores predeterminados de subida configurados para un perfil. |
| [`ytup defaults set`](#ytup-defaults-set) | Establece o combina valores predeterminados de subida validados para un perfil. |
| [`ytup defaults clear`](#ytup-defaults-clear) | Borra todos o algunos valores predeterminados de subida de un perfil. |
| [`ytup upload`](#comando-upload) | Valida, sube como privado con reanudación automática, adjunta recursos y publica o programa. |
| [`ytup update`](#comando-update) | Lee los valores actuales de YouTube, previsualiza un diff antes/después y edita un vídeo ya subido. |
| [`ytup playlist list`](#ytup-playlist-list) | Enumera las listas de reproducción pertenecientes al canal con sesión iniciada. |
| [`ytup playlist show`](#ytup-playlist-show) | Muestra metadatos, localizaciones y, opcionalmente, los elementos de vídeo de una lista de reproducción. |
| [`ytup playlist create`](#ytup-playlist-create) | Crea una nueva lista de reproducción con título, descripción, privacidad, idioma y localizaciones. |
| [`ytup playlist update`](#ytup-playlist-update) | Lee los valores actuales de la lista de reproducción, previsualiza un diff y edita sus metadatos o localizaciones. |
| [`ytup playlist add`](#ytup-playlist-add) | Añade uno o más vídeos a una lista de reproducción (con posición basada en 1 opcional). |
| [`ytup playlist remove`](#ytup-playlist-remove) | Retira uno o más vídeos de una lista de reproducción por ID de vídeo o ID de elemento de lista. |
| [`ytup playlist move`](#ytup-playlist-move) | Mueve un vídeo a una nueva posición basada en 1 en una lista de reproducción con ordenación manual. |
| [`ytup validate`](#comando-validate) | Valida localmente un archivo de metadatos JSON de vídeo o de lista de reproducción frente a su esquema y los límites de YouTube. |
| [`ytup schema`](#comando-schema) | Imprime o escribe en un archivo el JSON Schema para archivos de metadatos de vídeo o de lista de reproducción. |

## Opciones comunes

| Opción | Se aplica a | Notas |
| --- | --- | --- |
| `--help`, `-h`, `-?` | Todos los comandos | Muestra la ayuda de uso del comando y sale. |
| `--verbose` | Todos los comandos | Muestra registros detallados de diagnóstico (los tokens y secretos siguen ocultos). |
| `--version` | Raíz (`ytup`) | Muestra la versión instalada de la CLI (`ytup --version`). |
| `--json` | Todos excepto `schema` | Escribe una salida JSON legible por máquina en `stdout`. Consulta [Scripts y automatización](../guides/automation.md#salida---json-legible-por-máquina). |
| `--dry-run` | Comandos modificadores | Previsualiza los cambios sin escribir en `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`, `upload`, `update` y `playlist create`/`update`/`add`/`remove`/`move`. |
| `--no-input` | `auth init`, `auth remove`, `upload`, `update`, `playlist *` | Nunca pregunta ni abre el navegador; la falta de valores obligatorios o de opciones de confirmación sale con código `2` o `3`. |
| `--profile <name>` | Comandos con soporte de perfil | Perfil de destino (en kebab-case) para `auth` (excepto `list`), `defaults`, `upload`, `update` y `playlist`; obligatorio en `auth switch` y `auth remove`. Prevalece sobre [`YTUP_PROFILE`](#variables-de-entorno). |
| `--client-secret <path>` | OAuth y `validate` | Ruta al `client_secret.json` de aplicación de escritorio para `auth login`/`status`/`logout`/`remove`, `upload`, `update`, `playlist` y `validate`. Prevalece sobre [`YTUP_CLIENT_SECRET`](#variables-de-entorno) (`auth init` usa un argumento posicional). |

## Comandos `auth`

Gestionan los archivos de cliente OAuth de aplicación de escritorio, los inicios de sesión con Google y los perfiles con nombre.

### `ytup auth init`

Uso: `ytup auth init [file]`

Instala el archivo de cliente OAuth descargado en `~/.ytup/client_secret.json` (o en `~/.ytup/profiles/<name>/client_secret.json` con `--profile`), legible únicamente por tu usuario, y elimina la descarga. Sin `[file]`, propone el `client_secret*.json` más reciente de la carpeta Descargas o corrige los permisos de un cliente ya instalado.

| Opción | Notas |
| --- | --- |
| `[file]` | Ruta opcional a un archivo JSON OAuth de aplicación de escritorio descargado. |
| `--keep` | Conserva el archivo descargado original en lugar de eliminarlo tras la instalación. |
| `--force` | Sustituye un ID de cliente instalado distinto sin pedir confirmación (elimina los inicios de sesión locales afectados). |

**Opciones comunes**: `--profile`, `--no-input`, `--dry-run`, `--json` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup auth login`

Uso: `ytup auth login`

Inicia sesión con Google en el navegador para un perfil. Solicita `youtube.force-ssl`, `openid` y `email` de forma predeterminada. Pide un nombre de perfil en el primer inicio de sesión (valor predeterminado: `default`).

| Opción | Notas |
| --- | --- |
| `--switch` | Activa este perfil inmediatamente después de iniciar sesión. |
| `--upload-only` | Solicita permisos de mínimo privilegio `youtube.upload` + `youtube.readonly` (subidas privadas, miniaturas y `update --dry-run` de solo lectura sin subtítulos). |
| `--force` | Vuelve a iniciar sesión sin pedir confirmación cuando el perfil ya tiene sesión iniciada. |
| `--timeout <seconds>` | Sustituye el tiempo de espera de 5 minutos para iniciar sesión en el navegador (entre `10` y `3.600` segundos). |

**Opciones comunes**: `--profile`, `--json`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup auth switch`

Uso: `ytup auth switch --profile <name>`

Establece un perfil existente como el perfil activo.

**Opciones comunes**: `--profile` (obligatoria), `--json` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup auth list`

Uso: `ytup auth list`

Lista los perfiles existentes, marca el activo (`*`) y muestra el estado de inicio de sesión, la cuenta de Google, el canal de YouTube, el origen del cliente OAuth y los valores predeterminados configurados.

- **Opciones comunes**: `--json` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup auth status`

Uso: `ytup auth status`

Muestra el archivo de secreto de cliente del perfil activo (o del indicado), las advertencias de permisos, el estado de inicio de sesión, la cuenta de Google, el canal de YouTube, los permisos concedidos y un resumen de los valores predeterminados de subida. Los valores de los tokens nunca se muestran.

- **Opciones comunes**: `--profile`, `--json`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup auth logout`

Uso: `ytup auth logout`

Revoca el acceso en Google y elimina el token local de un perfil, o de todos los perfiles con sesión iniciada mediante `--all`. Conserva los valores predeterminados de subida y los archivos de cliente OAuth.

| Opción | Notas |
| --- | --- |
| `--all` | Cierra la sesión de todos los perfiles autenticados a la vez (no se puede combinar con `--profile`). |
| `--no-revoke` | Elimina solo los tokens locales sin revocar la concesión en Google. |

**Opciones comunes**: `--profile`, `--dry-run`, `--json`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup auth remove`

Uso: `ytup auth remove --profile <name>`

Elimina permanentemente cualquier perfil (incluido `default`): revoca y elimina su token y borra su carpeta local (valores predeterminados de subida, progreso guardado y cualquier cliente OAuth específico del perfil). Si el perfil eliminado era el activo, cambia al primer perfil restante o borra la selección activa.

| Opción | Notas |
| --- | --- |
| `--profile <name>` | Obligatoria. Nombre del perfil que se va a eliminar. |
| `--force` | Omite la confirmación interactiva. |
| `--no-revoke` | Elimina los archivos locales sin revocar la concesión en Google. |

**Opciones comunes**: `--no-input`, `--dry-run`, `--json`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

## Comandos `defaults`

Gestionan valores predeterminados de subida reutilizables por perfil (se aplican solo durante `ytup upload`, nunca en `ytup update`).

### `ytup defaults show`

Uso: `ytup defaults [show]`

Muestra los valores predeterminados de subida configurados para el perfil activo o especificado (`show` es opcional).

- **Opciones comunes**: `--profile`, `--json` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup defaults set`

Uso: `ytup defaults set [default options]`

Establece o combina los valores predeterminados de subida de un perfil (se validan antes de guardarse). Los campos omitidos conservan sus valores actuales; establecer `--description` sustituye un `--description-file` guardado y viceversa.

- **Opciones de campo aceptadas**: `--description` (`-d`), `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable` y `--license` (con las mismas reglas de valor que el [comando `upload`](#comando-upload)).
- **Opciones comunes**: `--profile`, `--dry-run`, `--json` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup defaults clear`

Uso: `ytup defaults clear [--all | <field flags>]`

Borra todos o determinados valores predeterminados de subida de un perfil.

| Opción | Notas |
| --- | --- |
| `--all` | Borra todos los valores predeterminados de subida guardados para el perfil. |
| `<field flags>` | Una o más opciones de campo para borrar: `--description`, `--description-file`, `--tags`, `--category`, `--language`, `--playlist`, `--privacy`, `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, `--license`. |

**Opciones comunes**: `--profile`, `--dry-run`, `--json` (consulta [Opciones comunes](#opciones-comunes)).

## Comando `upload`

Uso: `ytup upload [options]`

Valida las entradas, muestra un resumen (con perfil, cuenta, canal, pasos y cuota), sube el vídeo como privado con reanudación paso a paso, adjunta la miniatura, los subtítulos y la lista de reproducción, y finalmente publica o programa.

`--video` (`-v`) es una opción con nombre en lugar de un argumento posicional para que cada entrada sea explícita y ningún valor pasado a `--tags` o `--caption` se interprete erróneamente como la ruta del vídeo. Para consultar los campos correspondientes en el JSON de `--meta`, consulta [Metadatos JSON y esquema](metadata-schema.md#campos-del-esquema).

| Opción | Notas |
| --- | --- |
| `--video`, `-v` `<file>` | Opcional en la línea de comandos; puede proceder del JSON o de una pregunta interactiva. |
| `--meta`, `-m` `<file>` | Archivo de metadatos JSON. Las rutas relativas que contiene se resuelven respecto a su carpeta. |
| `--title`, `-t` | De 1 a 100 caracteres, sin `<` ni `>`. |
| `--description`, `-d` | Como máximo 5.000 caracteres, sin `<` ni `>`. |
| `--description-file` `<file>` | Archivo de texto (`.txt`, `.md`) que contiene la descripción (como máximo 64 KB). |
| `--tags` `<tags>` | Separadas por comas o espacios; repetible. Sustituye las etiquetas del archivo de metadatos. |
| `--category` | ID de categoría (`"28"`) o nombre reconocido (`"Science & Technology"`). |
| `--language` | Código BCP-47 (como `ko` o `en-US`). Establece tanto `snippet.defaultLanguage` como `snippet.defaultAudioLanguage`. Obligatorio cuando se define `localizations`. |
| `--localized-title` `<lang>=<title>` | Acepta varios valores separados por espacios o repetición de la opción. De 1 a 100 caracteres, sin `<` ni `>`. Se combina con `--meta` por idioma. |
| `--localized-description` `<lang>=<text>` | Acepta varios valores separados por espacios o repetición de la opción. De 1 a 5.000 caracteres, sin `<` ni `>`. Se combina con `--meta` por idioma; no la combines con `--localized-description-file` para el mismo idioma. |
| `--localized-description-file` `<lang>=<file>` | Acepta varios valores separados por espacios o repetición de la opción. Archivo de texto (`.txt`, `.md`) con la descripción localizada. Se combina con `--meta` por idioma; no la combines con `--localized-description` para el mismo idioma. |
| `--thumbnail` `<file>` | `.jpg`, `.jpeg` o `.png`, de como máximo 50 MB (2 MB para vídeos en la categoría Movies). Requiere un canal verificado. |
| `--caption` `<lang>=<file>` | Acepta varios valores separados por espacios (`en=en.srt ko=ko.vtt`) o repetición de la opción. Sustituye la pista del archivo de metadatos para ese mismo idioma. |
| `--playlist` | ID de lista de reproducción o URL de lista que contenga `list=`. |
| `--privacy` | `private` (predeterminado), `unlisted` o `public`. Las subidas son siempre privadas hasta el último paso. |
| `--publish-at` `<datetime>` | Fecha y hora ISO 8601, por ejemplo `2028-01-15T09:00:00+09:00` (hora local si no lleva desplazamiento). Programa una publicación pública. |
| `--made-for-kids` `<bool>` | `true` o `false`. No se envía salvo que se especifique. |
| `--synthetic-media` `<bool>` | Declaración de contenido generado o alterado con IA (`true` o `false`). No se envía salvo que se especifique. |
| `--embeddable` `<bool>` | `true` o `false`. No se envía salvo que se especifique. |
| `--public-stats-viewable` `<bool>` | `true` o `false`. No se envía salvo que se especifique. |
| `--license` | `youtube` o `creativeCommon`. No se envía salvo que se especifique. |
| `--yes`, `-y` | Omite la confirmación interactiva. |
| `--restart` | Descarta el progreso guardado para este archivo de vídeo (en el perfil seleccionado) e inicia una nueva subida. |

**Opciones comunes**: `--no-input`, `--dry-run` (valida y muestra el plan sin iniciar sesión ni subir), `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

## Comando `update`

Uso: `ytup update [options]`

Lee los valores actuales en YouTube, muestra un diff antes/después junto con la estimación de cuota y edita metadatos, localizaciones, miniatura, subtítulos, listas de reproducción o visibilidad de un vídeo ya subido. Para consultar los campos correspondientes en el JSON de `--meta`, consulta [Metadatos JSON y esquema](metadata-schema.md#campos-del-esquema).

| Opción | Notas |
| --- | --- |
| `--video-id` `<id-or-url>` | ID de vídeo de YouTube de 11 caracteres o URL (`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/` o URL de Studio). |
| `--video`, `-v` `<file>` | Archivo de vídeo local subido previamente con `ytup` en el perfil seleccionado; resuelve el ID de vídeo desde el progreso guardado. |
| `--meta`, `-m` `<file>` | Archivo de metadatos JSON. Las rutas relativas se resuelven respecto a su carpeta. Las opciones prevalecen sobre sus valores. |
| `--title`, `-t` | Nuevo título: de 1 a 100 caracteres, sin `<` ni `>`. |
| `--description`, `-d` | Nueva descripción: como máximo 5.000 caracteres, sin `<` ni `>`. |
| `--description-file` `<file>` | Lee la nueva descripción desde un archivo `.txt` o `.md`. |
| `--clear-description` | Borra la descripción existente. |
| `--tags` `<tags>` | Sustituye las etiquetas (separadas por comas o espacios; repetible). |
| `--clear-tags` | Borra todas las etiquetas existentes. |
| `--category` | ID de categoría o nombre reconocido. |
| `--language` | Código de idioma BCP-47 predeterminado (`snippet.defaultLanguage` y `snippet.defaultAudioLanguage`). |
| `--localized-title` `<lang>=<title>` | Combina un título localizado por idioma; repetible. |
| `--localized-description` `<lang>=<text>` | Combina una descripción localizada por idioma; repetible. |
| `--localized-description-file` `<lang>=<file>` | Lee una descripción localizada desde un archivo `.txt` o `.md`; repetible. |
| `--remove-localization` `<lang>` | Elimina una localización mediante su código de idioma BCP-47; repetible. |
| `--thumbnail` `<file>` | Sube una nueva miniatura personalizada (`.jpg`, `.jpeg` o `.png`; como máximo 50 MB, o 2 MB para Movies). Requiere un canal verificado. |
| `--force-thumbnail` | Vuelve a subir la miniatura de `--meta` aunque coincida con la huella digital guardada. |
| `--caption` `<lang>=<file>` | Añade una pista de subtítulos o sustituye una pista no ASR coincidente de ese idioma (como máximo 20 MiB al sustituir); repetible. |
| `--playlist` `<playlist>` | Añade el vídeo a una o más listas de reproducción (ID o URL; repetible; se omite si ya está presente). |
| `--remove-playlist` `<playlist>` | Retira el vídeo de una o más listas de reproducción (ID o URL; repetible). |
| `--privacy` | `private`, `unlisted` o `public`. Cancela una programación existente salvo que también se especifique `--publish-at`. |
| `--publish-at` `<datetime>` | Programa una publicación pública futura (ISO 8601; hora local si no lleva desplazamiento). |
| `--made-for-kids` `<bool>` | Declara si el vídeo está creado para niños (`true` o `false`). |
| `--synthetic-media` `<bool>` | Declara contenido realista alterado o sintético generado con IA (`true` o `false`). |
| `--embeddable` `<bool>` | Indica si otros sitios pueden insertar el vídeo (`true` o `false`). |
| `--public-stats-viewable` `<bool>` | Indica si las estadísticas ampliadas son visibles públicamente (`true` o `false`). |
| `--license` | `youtube` o `creativeCommon`. |
| `--yes`, `-y` | Omite la confirmación interactiva (obligatoria con `--no-input` o `--json` para aplicar escrituras reales). |

**Opciones comunes**: `--no-input`, `--dry-run` (inicia sesión con permiso de lectura para mostrar el diff sin escribir), `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

## Comandos `playlist`

Enumera, inspecciona, crea y actualiza listas de reproducción de YouTube y gestiona sus elementos de vídeo. La eliminación de listas de reproducción (`playlists.delete`) se excluye intencionadamente.

### `ytup playlist list`

Uso: `ytup playlist list [options]`

Enumera las listas de reproducción pertenecientes al canal con sesión iniciada (`playlists.list`, `youtube.readonly`, 1 unidad de cuota por página de 50).

| Opción | Notas |
| --- | --- |
| `--privacy` | Filtra las listas de reproducción por privacidad: `private`, `unlisted` o `public`. |
| `--limit` `<count>` | Número máximo de listas de reproducción que se devuelven (`1` o superior). |

**Opciones comunes**: `--no-input`, `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup playlist show`

Uso: `ytup playlist show [options]`

Muestra los metadatos, las localizaciones y, opcionalmente, los elementos de vídeo de una lista de reproducción (`playlists.list`, 1 unidad; `youtube.readonly`).

| Opción | Notas |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID de lista de reproducción, `youtube.com/playlist?list=<id>` o `studio.youtube.com/playlist/<id>/videos`. Se solicita de forma interactiva si se omite. |
| `--items` | Incluye los elementos de vídeo de la lista de reproducción (`playlistItems.list`, 1 unidad por página de 50) con posiciones basadas en 1 e ID de elemento. |
| `--limit` `<count>` | Número máximo de elementos que se obtienen (`1` o superior; requiere `--items`). |

**Opciones comunes**: `--no-input`, `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup playlist create`

Uso: `ytup playlist create [options]`

Crea una nueva lista de reproducción (`playlists.insert`, 50 unidades de cuota, `youtube.force-ssl`).

| Opción | Notas |
| --- | --- |
| `--meta`, `-m` `<file>` | Archivo JSON de metadatos de lista de reproducción (`ytup-playlist.schema.json`). Las rutas relativas que contiene se resuelven respecto a su carpeta. Las opciones de CLI prevalecen sobre sus valores. |
| `--title`, `-t` | Obligatorio (o procedente de `--meta` / pregunta interactiva). De 1 a 150 caracteres, sin `<`, `>` ni `U+2028`. |
| `--description`, `-d` | Como máximo 5.000 caracteres, sin `<` ni `>`. |
| `--description-file` `<file>` | Lee la descripción desde un archivo `.txt` o `.md` (como máximo 64 KB). |
| `--privacy` | `private` (predeterminado), `unlisted` o `public`. |
| `--language` | Código de idioma BCP-47 predeterminado (`snippet.defaultLanguage`). Obligatorio cuando se definen localizaciones. |
| `--localized-title` `<lang>=<title>` | Título localizado (de 1 a 150 caracteres). Acepta varios valores separados por espacios o repetición de la opción; se combina con `--meta` por idioma. |
| `--localized-description` `<lang>=<text>` | Descripción localizada opcional (como máximo 5.000 caracteres). Acepta varios valores separados por espacios o repetición de la opción; se combina con `--meta` por idioma. |
| `--localized-description-file` `<lang>=<file>` | Lee una descripción localizada desde un archivo `.txt` o `.md`. Acepta varios valores separados por espacios o repetición de la opción; se combina con `--meta` por idioma. |
| `--yes`, `-y` | Omite la confirmación interactiva (obligatoria con `--no-input` o `--json` para aplicar escrituras reales). |

**Opciones comunes**: `--no-input`, `--dry-run` (valida localmente y muestra el plan sin iniciar sesión ni escribir), `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup playlist update`

Uso: `ytup playlist update [options]`

Lee los valores actuales de YouTube (`playlists.list`, 1 unidad, `youtube.readonly`), previsualiza un diff antes/después, conserva los campos `description`, `defaultLanguage` y `localizations` no modificados y actualiza la lista de reproducción (`playlists.update`, 50 unidades, `youtube.force-ssl`).

| Opción | Notas |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID o URL de lista de reproducción. Se solicita de forma interactiva si se omite. |
| `--meta`, `-m` `<file>` | Archivo JSON de metadatos de lista de reproducción (`ytup-playlist.schema.json`). Las rutas relativas se resuelven respecto a su carpeta. Las opciones de CLI prevalecen sobre sus valores; `"description": ""` o `"language": ""` borra esos campos. |
| `--title`, `-t` | Nuevo título: de 1 a 150 caracteres, sin `<`, `>` ni `U+2028`. |
| `--description`, `-d` | Nueva descripción: como máximo 5.000 caracteres, sin `<` ni `>`. |
| `--description-file` `<file>` | Lee la nueva descripción desde un archivo `.txt` o `.md`. |
| `--clear-description` | Borra la descripción existente. |
| `--privacy` | `private`, `unlisted` o `public`. |
| `--language` | Código de idioma BCP-47 predeterminado (`snippet.defaultLanguage`). |
| `--clear-language` | Borra el idioma predeterminado (solo permitido cuando no quedan localizaciones). |
| `--localized-title` `<lang>=<title>` | Combina un título localizado por idioma. Acepta varios valores separados por espacios o repetición de la opción. |
| `--localized-description` `<lang>=<text>` | Combina una descripción localizada por idioma. Acepta varios valores separados por espacios o repetición de la opción. |
| `--localized-description-file` `<lang>=<file>` | Lee una descripción localizada desde un archivo `.txt` o `.md`. Acepta varios valores separados por espacios o repetición de la opción. |
| `--remove-localization` `<lang>` | Elimina una localización mediante su código de idioma BCP-47. Acepta varios valores separados por espacios o repetición de la opción. |
| `--yes`, `-y` | Omite la confirmación interactiva (obligatoria con `--no-input` o `--json` para aplicar escrituras reales). |

**Opciones comunes**: `--no-input`, `--dry-run` (lee con `youtube.readonly` y muestra el diff sin escribir), `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup playlist add`

Uso: `ytup playlist add [options]`

Inspecciona la lista de reproducción (`playlists.list` y `playlistItems.list`, `youtube.readonly`) y añade uno o más vídeos (`playlistItems.insert`, 50 unidades por cada vídeo añadido, `youtube.force-ssl`).

| Opción | Notas |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID o URL de la lista de reproducción de destino. Se solicita de forma interactiva si se omite. |
| `--video-id` `<id-or-url>` | Uno o más ID o URL de vídeos de YouTube. Acepta varios valores separados por espacios o repetición de la opción; omite los vídeos que ya están en la lista salvo que se especifique `--allow-duplicates`. |
| `--position` `<number>` | Posición de destino basada en 1 opcional (`1` = primer vídeo). Requiere ordenación manual en YouTube Studio. Varios vídeos se insertan de forma secuencial a partir de `<number>`. |
| `--allow-duplicates` | Inserta los vídeos aunque ya figuren en la lista de reproducción. |
| `--yes`, `-y` | Omite la confirmación interactiva (obligatoria con `--no-input` o `--json` para aplicar escrituras reales). |

**Opciones comunes**: `--no-input`, `--dry-run` (lee con `youtube.readonly` y previsualiza los vídeos que se añadirán sin escribir), `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup playlist remove`

Uso: `ytup playlist remove [options]`

Inspecciona la lista de reproducción (`playlists.list` y `playlistItems.list`, `youtube.readonly`) y retira uno o más vídeos (`playlistItems.delete`, 50 unidades por elemento, `youtube.force-ssl`). No elimina el vídeo ni la lista de reproducción.

| Opción | Notas |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID o URL de la lista de reproducción de destino. Se solicita de forma interactiva si se omite. |
| `--video-id` `<id-or-url>` | Uno o más ID o URL de vídeos para retirar de la lista de reproducción. Acepta varios valores separados por espacios o repetición de la opción. |
| `--item-id` `<item-id>` | Uno o más ID concretos de elementos de la lista de reproducción (obtenidos con `playlist show --items`) para retirar. Acepta varios valores separados por espacios o repetición de la opción. |
| `--yes`, `-y` | Omite la confirmación interactiva (obligatoria con `--no-input` o `--json` para aplicar escrituras reales). |

**Opciones comunes**: `--no-input`, `--dry-run` (lee con `youtube.readonly` y previsualiza los elementos que se retirarán sin escribir), `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

### `ytup playlist move`

Uso: `ytup playlist move [options]`

Lee los elementos de la lista de reproducción (`playlists.list` y `playlistItems.list`, `youtube.readonly`) y mueve un vídeo a una nueva posición basada en 1 en una lista de reproducción con ordenación manual (`playlistItems.update`, `part=snippet`, 50 unidades, `youtube.force-ssl`).

| Opción | Notas |
| --- | --- |
| `--playlist-id` `<id-or-url>` | ID o URL de la lista de reproducción de destino. Se solicita de forma interactiva si se omite. |
| `--video-id` `<id-or-url>` | ID o URL del vídeo que se va a mover. No lo combines con `--item-id`. |
| `--item-id` `<item-id>` | ID concreto del elemento de la lista de reproducción (obtenido con `playlist show --items`) que se va a mover. Obligatorio cuando el mismo vídeo aparece varias veces en la lista. |
| `--position` `<number>` | Posición de destino basada en 1 (`1` = primer vídeo). Requiere ordenación manual en YouTube Studio. |
| `--yes`, `-y` | Omite la confirmación interactiva (obligatoria con `--no-input` o `--json` para aplicar escrituras reales). |

**Opciones comunes**: `--no-input`, `--dry-run` (lee con `youtube.readonly` y previsualiza el cambio de posición sin escribir), `--json`, `--profile`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

## Comando `validate`

Uso: `ytup validate [--playlist] <meta.json>`

Comprueba localmente un archivo de metadatos de vídeo o de lista de reproducción frente a su esquema y los límites de YouTube sin iniciar sesión ni llamar a YouTube.

| Argumento / Opción | Notas |
| --- | --- |
| `<meta.json>` | Ruta obligatoria al archivo de metadatos JSON que se va a validar. |
| `--playlist` | Valida frente al esquema de listas de reproducción (`ytup-playlist.schema.json`) y los límites de listas de reproducción en lugar de metadatos de vídeo. |

**Opciones comunes**: `--json`, `--client-secret` (consulta [Opciones comunes](#opciones-comunes)).

## Comando `schema`

Uso: `ytup schema [--playlist] [--output <file>]`

Imprime el JSON Schema para archivos de metadatos de vídeo o de lista de reproducción en `stdout` o lo guarda en un archivo.

| Opción | Notas |
| --- | --- |
| `--playlist` | Emite el esquema de metadatos de listas de reproducción (`ytup-playlist.schema.json`) en lugar del esquema de metadatos de vídeo. |
| `--output`, `-o` `<file>` | Escribe el esquema generado en `<file>` en lugar de imprimirlo en `stdout`. |

**Opciones comunes**: `--help`, `--verbose` (no acepta `--json` ni `--dry-run`; consulta [Opciones comunes](#opciones-comunes)).

## Variables de entorno

| Variable | Opción de CLI equivalente | Propósito |
| --- | --- | --- |
| `YTUP_HOME` | — | Ruta absoluta que sustituye a la carpeta de configuración predeterminada `~/.ytup` (`%USERPROFILE%/.ytup` en Windows). |
| `YTUP_PROFILE` | [`--profile`](#opciones-comunes) | Prevalece sobre el perfil activo guardado en `config.json`. |
| `YTUP_CLIENT_SECRET` | [`--client-secret`](#opciones-comunes) | Prevalece sobre los archivos `client_secret.json` instalados por perfil y compartidos. |

## Códigos de salida

| Código de salida | Significado |
| --- | --- |
| `0` | Éxito, incluidos `--dry-run`, «ya subido» y «sin cambios que aplicar». |
| `1` | Falló la subida, la actualización o la llamada a la API, o rechazaste la confirmación. |
| `2` | Metadatos u opciones no válidos, valor obligatorio ausente o falta `--yes` o `--force` en modo sin preguntas interactivas. |
| `3` | Se requiere inicio de sesión o este ha fallado. |
| `130` | Cancelado con Ctrl+C / SIGTERM. |

## Orden de las opciones

`--help` enumera los comandos y opciones por orden de tarea en lugar de orden alfabético (siguiendo las convenciones de [clig.dev](https://clig.dev/#help) y `dotnet`; System.CommandLine conserva el orden de declaración):

1. Argumentos posicionales (mostrados en su propia sección).
2. Opciones principales, en el mismo orden que el archivo de metadatos (destino/metadatos, detalles, localizaciones, adjuntos, visibilidad).
3. Opciones de detalle que la mayoría de ejecuciones dejan sin definir (declaraciones de estado como `--made-for-kids`).
4. Controles de ejecución (`--no-input`, `--yes`, `--dry-run`, `--restart`, `--force`, `--json`).
5. Anulaciones de configuración (`--profile`, `--client-secret`).
6. Opciones comunes añadidas automáticamente (`--help`, `-h`, `-?`, `--version` en raíz, `--verbose`).

Los comandos de nivel superior se muestran por orden de uso: `auth`, `defaults`, `upload`, `update`, `playlist`, seguidos de los comandos auxiliares `validate` y `schema`.
