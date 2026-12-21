# Subir vídeos

Sube, configura y publica o programa vídeos de YouTube de forma interactiva, con opciones de línea de comandos o desde un archivo de metadatos JSON, con reanudación automática paso a paso en caso de fallo.

Cada subida se valida primero frente a los límites de YouTube, se sube como **privado**, se actualiza con su miniatura, subtítulos y lista de reproducción, y solo entonces cambia a `unlisted`, `public` o publicación programada. Si algún paso falla o se interrumpe, el vídeo permanece privado.

## Modo interactivo

Ejecuta `ytup upload` sin opciones de metadatos para recorrer todos los campos paso a paso:

```bash
ytup upload
```

- Si pasas únicamente el vídeo (`ytup upload --video demo.mp4`), `ytup` omite la pregunta del archivo y te pide el resto: título, descripción, etiquetas, miniatura, subtítulos, títulos y descripciones localizados opcionales y privacidad o programación.
- La descripción se abre en `$VISUAL` o `$EDITOR`, con respaldo al Bloc de notas en Windows y a `nano` o `vi` en el resto de plataformas. Si el editor regresa inmediatamente (como VS Code sin `--wait` o el Bloc de notas con pestañas), `ytup` espera hasta que pulses Intro.
- Si decides incluir localizaciones, `ytup` solicita el idioma principal (`language`, salvo que los valores predeterminados del perfil ya lo definan) y luego pide el código, el título y la descripción obligatoria de cada idioma (escrita en el editor o leída desde un archivo `.txt` o `.md`).
- Cuando tu perfil dispone de [valores predeterminados de subida](profiles-and-defaults.md#valores-predeterminados-de-subida-por-perfil), rechazar el editor conserva la descripción predeterminada, abrir el editor la precarga como plantilla editable, dejar las etiquetas vacías conserva las etiquetas predeterminadas y la privacidad predeterminada aparece en primer lugar en el selector de visibilidad.
- Antes de iniciar la subida, `ytup` muestra un resumen con el perfil, la cuenta, el canal de destino, los pasos, los ámbitos necesarios y la cuota, y pide confirmación.

## Opciones de línea de comandos

Pasa los metadatos directamente en la línea de comandos para subidas puntuales o scripts de shell:

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --tags dotnet ai \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-description-file ko=description-ko.md \
  --thumbnail thumb.png \
  --caption en=en.srt ko=ko.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2028-01-15T09:00:00+09:00
```

- Si lees esto en GitHub, sustituye las continuaciones de línea `\` finales por acentos graves (`` ` ``) en PowerShell o escribe el comando en una sola línea (en el sitio web de documentación, cambia a la pestaña **PowerShell**).
- `-v` es la forma abreviada de `--video`, `-m` de `--meta`, `-t` de `--title`, `-d` de `--description` y `-y` de `--yes`.
- `--tags`, `--caption`, `--localized-title`, `--localized-description` y `--localized-description-file` aceptan varios valores separados por espacios o repetición de la opción. Las etiquetas también pueden separarse por comas; entrecomilla cualquier valor que contenga espacios.
- `--publish-at` debe ser una fecha futura (en hora local si no se especifica desplazamiento UTC). YouTube solo programa publicaciones públicas.
- Cuando pasas cualquier opción de metadatos además de `--video`, `ytup` solo pregunta por los valores obligatorios que falten: el archivo de vídeo, el título y `language` cuando se define `localizations` (a menos que los valores predeterminados del perfil lo aporten).

Consulta [Comandos y opciones](../reference/commands.md#comando-upload) para ver todas las opciones de `upload`.

## Metadatos JSON

Almacena metadatos de subida reutilizables en un archivo JSON con validación y autocompletado respaldados por esquema en VS Code:

```bash
# Opcional: valida en local con cuota 0
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
ytup upload --video demo.mp4 --meta video.json
```

Las opciones de CLI prevalecen sobre los metadatos JSON campo por campo, y ambas prevalecen sobre los valores predeterminados de subida del perfil. Consulta [Metadatos JSON y esquema](../reference/metadata-schema.md) para ver el ejemplo completo del esquema, la precedencia de combinación y las reglas de resolución de rutas.

Prueba el ejemplo integrado del repositorio (que incluye un vídeo de prueba de 10 segundos, descripciones multilingües, miniatura y subtítulos) en [`samples/`](../../../samples/):

```bash
ytup upload --meta samples/video.json --dry-run
```

## Reanudación y `--restart`

Pulsar Ctrl+C detiene `ytup` de forma ordenada en cualquier pregunta o paso con el código de salida `130`. Si un comando no se detiene al instante, vuelve a pulsar Ctrl+C (pasado medio segundo) para salir de inmediato.

`ytup` guarda el progreso de subida tras cada paso completado, de forma aislada por perfil:

- **Reanudar tras un fallo o Ctrl+C**: corrige la causa (por ejemplo, verifica tu canal para miniaturas personalizadas o restablece la conexión de red) y vuelve a ejecutar exactamente el mismo comando. Los pasos ya completados se omiten y una subida de archivo interrumpida se reanuda desde su sesión de subida reanudable guardada.
- **Protección contra duplicados**: si todos los pasos ya se han completado para ese archivo y perfil, `ytup` muestra la URL del vídeo existente y finaliza con código `0` en lugar de subir un duplicado.
- **Metadatos modificados en un archivo ya subido**: si editas `title`, `description`, `tags`, `category`, `language`, `localizations` o indicadores de estado y vuelves a ejecutar `ytup upload`, `ytup` advierte de que esos cambios no se han aplicado e imprime un comando `ytup update` para aplicarlos.
- **Iniciar una nueva subida con `--restart`**: ignora el progreso guardado y sube el archivo como un vídeo totalmente nuevo (el vídeo anterior permanece en YouTube). El progreso guardado se descarta justo antes de comenzar la subida real, por lo que `--restart --dry-run` o rechazar la confirmación mantiene intacto el progreso guardado.

Consulta [Límites y cuota de la API de YouTube](../reference/limits-and-quota.md) para ver las reglas de validación y detalles de cuota, y [Descripción general de la arquitectura](../architecture/overview.md#flujo-de-subida) para saber cómo funciona internamente el flujo de subida reanudable.
