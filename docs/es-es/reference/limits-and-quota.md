# Límites y cuota de la API de YouTube

Referencia única de todas las reglas de validación local que aplica `ytup`, costes de cuota y ámbitos OAuth de la YouTube Data API v3, particularidades de la plataforma y funciones no admitidas.

## Reglas de validación local

`ytup validate` (incluido `--playlist`), `ytup upload`, `ytup upload --dry-run` y `ytup playlist` ejecutan estas comprobaciones antes de consumir cuota de la API (`ytup update` y `ytup playlist update` aplican las mismas restricciones a los campos editados):

| Campo | Regla estricta (error) | Advertencias y notas |
| --- | --- | --- |
| `video` | Obligatorio en `upload`. El archivo existe, tiene una extensión de vídeo permitida y pesa como máximo **256 GB**. | Advertencia en `validate` si se omite (puede pasarse mediante `--video`). |
| `title` | Obligatorio en `upload`. **De 1 a 100 caracteres**, sin `<` ni `>`. | |
| `description` / `descriptionFile` | Como máximo **5.000 caracteres** (puntos de código Unicode), sin `<` ni `>`. Archivo `.txt` o `.md` de como máximo **64 KB**. Mutuamente excluyentes en una misma fuente. | Advertencia por encima de **5.000 bytes UTF-8** (~1.666 caracteres coreanos, japoneses o chinos). Consulta [Nota sobre el límite de descripción](#particularidades-de-la-api-de-youtube). |
| `tags` | Longitud combinada de como máximo **500 caracteres** según la fórmula de YouTube: las comas entre etiquetas cuentan (+1 cada una) y toda etiqueta que contenga un espacio suma +2 por las comillas. Sin `<`, `>` ni `,` dentro de una etiqueta. | Advertencias para etiquetas que YouTube acepta pero **descarta en silencio**: más de **100 caracteres**, un solo carácter ASCII o Latin-1 (como `a`) o duplicadas (las duplicadas que solo difieren en mayúsculas/minúsculas también pueden descartarse). |
| `thumbnail` | `.jpg`, `.jpeg` o `.png` con firma de archivo JPEG o PNG válida; como máximo **50 MB**, o **2 MB** cuando la categoría es Movies (`30`). | Requiere un [canal de YouTube verificado](https://www.youtube.com/verify). |
| `captions` | `lang` BCP-47 válido; extensión en `.srt`, `.vtt`, `.sbv`, `.sub`, `.ttml`, `.dfxp`, `.scc`, `.smi`, `.sami`, `.stl`, `.cap`; como máximo **100 MiB** (`captions.insert`) o **20 MiB** (`captions.update`); par `(lang, name)` único; `name` opcional de como máximo **150 caracteres**. | `captions.update` no puede sustituir pistas automáticas (ASR). |
| `category` | ID numérico (como `"28"`) o nombre de categoría reconocido (como `"Science & Technology"`). | Opcional; si se omite se aplica el valor predeterminado de YouTube. |
| `language` | Patrón BCP-47 (`^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$`), como `ko` o `en-US`. Obligatorio cuando `localizations` no está vacío. | Error en `upload`, advertencia en `validate` (ya que `--language` o `ytup defaults` pueden proporcionarlo). |
| `localizations` | Claves BCP-47 únicas (comparadas sin distinguir mayúsculas/minúsculas), todas distintas de `language`. Cada entrada requiere `title` (1–100 caracteres, sin `<>`) y `description` o `descriptionFile` (no ambos; 1–5.000 caracteres, no solo espacios en blanco, sin `<>`). | Cada descripción localizada también advierte por encima de 5.000 bytes UTF-8. Se envían en la misma llamada `videos.insert` (0 cuota adicional). |
| `playlist` | Formato válido de ID de lista de reproducción, URL con parámetro de consulta `list` o URL de lista de reproducción de YouTube Studio (`studio.youtube.com/playlist/<id>/...`). | |
| `title` de lista de reproducción (`ytup playlist`) | Obligatorio en `playlist create`. **De 1 a 150 caracteres**, sin `<`, `>` ni el separador de línea Unicode (`U+2028`). | Se aplica tanto al título predeterminado como a los títulos localizados de la lista. |
| `localizations` de lista de reproducción (`ytup playlist`) | Claves BCP-47 únicas (comparadas sin distinguir mayúsculas/minúsculas), todas distintas de `language`. Cada entrada requiere `title` (1–150 caracteres); `description` / `descriptionFile` es opcional (0–5.000 caracteres, sin `<>`). | Requiere `language` (`snippet.defaultLanguage`) siempre que no esté vacío. Cada descripción localizada también advierte por encima de 5.000 bytes UTF-8. |
| `--position` de lista de reproducción (`add` / `move`) | Número entero **basado en 1** (`1` o superior; `1` = primer vídeo). En `move`, no debe superar el número actual de elementos. | Advierte en `add` si la posición supera el número actual de elementos + 1. Requiere ordenación manual en YouTube Studio. |
| `publish.at` | Debe ser una fecha futura (ISO 8601; hora local sin desplazamiento). `publish.privacy` debe ser `public` o quedar sin definir. | YouTube solo programa publicaciones públicas; se envía en UTC RFC 3339 (`Z`). |
| Archivo de metadatos (`--meta`) | JSON/JSONC válido, como máximo **1 MB**, sin propiedades desconocidas (vídeo: `ytup.schema.json`, lista de reproducción: `ytup-playlist.schema.json`). | Se abre a través de `InputFileGuard`. Valídalo localmente con `ytup validate [--playlist]`. |

Los errores detienen el comando con el código de salida `2`. Las advertencias se muestran antes del resumen y no detienen una subida, una actualización ni un comando de lista de reproducción.

## Llamadas a la API, ámbitos y cuota diaria

La cuota de la YouTube Data API se contabiliza **por proyecto de Google Cloud**:

- **Cupo de `videos.insert`**: **100 llamadas diarias** de forma predeterminada (cupo independiente desde junio de 2026). Incluir `localizations` en `videos.insert` no consume cuota adicional.
- **Cupo diario compartido**: **10.000 unidades diarias** repartidas entre el resto de métodos. `ytup` muestra la estimación exacta de cuota de los pasos planificados en el resumen y en la salida `--json`.

| Llamada a la API | Ámbito utilizado | Cuota |
| --- | --- | --- |
| `channels.list` | `youtube.readonly` o `youtube.force-ssl` | 1 unidad (se ejecuta una vez al iniciar sesión para almacenar en caché el título y el identificador del canal) |
| `videos.insert` | `youtube.upload` o `youtube.force-ssl` | Cupo propio: 1 de 100 llamadas diarias |
| `videos.list` | `youtube.readonly` o `youtube.force-ssl` | 1 unidad |
| `videos.update` | `youtube.force-ssl` | 50 unidades |
| `thumbnails.set` | `youtube.upload` o `youtube.force-ssl` | 50 unidades |
| `captions.list` | `youtube.force-ssl` | 50 unidades |
| `captions.insert` | `youtube.force-ssl` | 400 unidades |
| `captions.update` | `youtube.force-ssl` | 450 unidades |
| `playlists.list` | `youtube.readonly` o `youtube.force-ssl` | 1 unidad (por página de hasta 50) |
| `playlists.insert` | `youtube.force-ssl` | 50 unidades |
| `playlists.update` | `youtube.force-ssl` | 50 unidades |
| `playlistItems.list` | `youtube.readonly` o `youtube.force-ssl` | 1 unidad (por página de hasta 50) |
| `playlistItems.insert` | `youtube.force-ssl` | 50 unidades |
| `playlistItems.update` | `youtube.force-ssl` | 50 unidades |
| `playlistItems.delete` | `youtube.force-ssl` | 50 unidades |

## Particularidades de la API de YouTube

- **Límite de descripción (caracteres frente a bytes UTF-8)**: la documentación anterior de la YouTube Data API (hasta noviembre de 2026) especificaba 5.000 bytes, mientras que la referencia actualizada el 3 de diciembre de 2026 indica 5.000 caracteres (en línea con la Ayuda de YouTube) sin registrar ningún cambio de comportamiento. Por ello, `ytup` emite un error por encima de 5.000 caracteres, muestra una advertencia por encima de 5.000 bytes UTF-8 y sugiere acortar a 5.000 bytes si YouTube devuelve `invalidDescription`.
- **Filtrado silencioso de etiquetas**: YouTube aplica el límite combinado de 500 caracteres antes del filtrado y luego descarta en silencio las etiquetas de más de 100 caracteres, las etiquetas de un único carácter ASCII o Latin-1 y las duplicadas. `ytup` avisa de antemano sobre estos casos.
- **Límite de miniatura personalizada y verificación**: desde el 14 de septiembre de 2026, las miniaturas personalizadas pueden pesar hasta 50 MB (2 MB en la categoría Movies) y requieren un canal verificado; `ytup` añade una indicación práctica si YouTube rechaza la miniatura.
- **Límites al sustituir subtítulos**: `captions.update` impone un límite multimedia de **20 MiB** (los archivos mayores de hasta 100 MiB fallan con HTTP 503) y rechaza las pistas de reconocimiento automático de voz (`ASR`) con HTTP 403. `ytup update` aplica el límite de 20 MiB localmente y omite las pistas ASR.
- **Bloqueo por Title Test & Compare**: actualizar `snippet.title` falla con `UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE` mientras hay un experimento activo de Title Test & Compare en YouTube Studio; `ytup` traduce este error con una recomendación práctica.
- **Visibilidad programada**: `status.publishAt` solo es válido con `privacyStatus: private` y una marca de tiempo UTC futura.
- **Borrado de campos al actualizar listas de reproducción**: `playlists.update` siempre requiere `snippet.title` y **borra** `snippet.description`, `snippet.defaultLanguage` y `localizations` siempre que se omiten (incluso cuando `localizations` se omite de `part`). Por ello, `ytup playlist update` siempre lee primero la lista de reproducción actual en YouTube y vuelve a enviar los campos no modificados.
- **Etiquetas de palabras clave obsoletas en listas de reproducción**: `playlists.snippet.tags` está obsoleto y YouTube lo ignora, por lo que `ytup playlist` no acepta `--tags`.
- **Ordenación de elementos de una lista de reproducción (`--position` / `move`)**: establecer o cambiar `snippet.position` en `playlistItems.insert`/`update` solo funciona cuando la **Ordenación** de la lista de reproducción está configurada como **Manual** en YouTube Studio. `ytup playlist move` envía únicamente `part=snippet` para conservar los valores existentes de `contentDetails.note`.
- **Listas de reproducción editables**: solo se pueden actualizar las listas de reproducción estándar de usuario (prefijo `PL`) y las de favoritos heredadas (prefijo `FL`); las listas del sistema devuelven `playlistOperationUnsupported`. `playlists.delete` se excluye intencionadamente de `ytup`.
- **Caducidad de tokens a los 7 días en Pruebas**: mientras la pantalla de consentimiento OAuth de Google permanezca en **Pruebas**, Google hace caducar los tokens de actualización a los 7 días (`invalid_grant`). `ytup` lo detecta e indica que vuelvas a ejecutar `ytup auth login`.

## Funciones no admitidas por la YouTube Data API v3 pública

Las siguientes funciones carecen de un endpoint público en la YouTube Data API v3 (comprobado frente a la revisión de descubrimiento `20261218` y `Google.Apis.YouTube.v3` 1.79.0.4355) y deben configurarse en la versión de escritorio de YouTube Studio:

- Pantallas finales y tarjetas
- Sustitución del archivo multimedia de un vídeo ya subido (`videos.update` no acepta contenido multimedia)
- Pistas de audio dobladas (multilingües)
- Miniaturas por idioma
- Etiquetas por idioma
