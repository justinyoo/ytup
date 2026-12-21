# Actualizar vídeos ya subidos

Edita los metadatos, localizaciones, miniatura personalizada, subtítulos, listas de reproducción o visibilidad de un vídeo de YouTube ya subido desde el terminal, con un diff antes/después y una estimación de cuota antes de escribir.

## Flujos habituales

Edita un título y etiquetas indicando el ID o la URL del vídeo (`youtu.be`, `watch?v=`, `shorts/`, `live/`, `embed/` o una URL de YouTube Studio):

```bash
ytup update \
  --video-id https://youtu.be/dQw4w9WgXcQ \
  --title "Updated title" \
  --tags dotnet ai
```

Resuelve el ID de vídeo a partir de un archivo subido previamente con `ytup` en el perfil seleccionado:

```bash
ytup update \
  --video demo.mp4 \
  --description-file description.md
```

Reutiliza un archivo de metadatos de subida (ignora `"video"` cuando se indica `--video-id` y omite miniaturas y subtítulos sin cambios) o abre el editor interactivo de selección de campos:

```bash
# Reutiliza un archivo de metadatos de subida
ytup update --video-id dQw4w9WgXcQ --meta video.json

# Editor interactivo con selección de campos
ytup update --video-id dQw4w9WgXcQ
```

Previsualiza el diff antes/después sin escribir nada (requiere haber iniciado sesión con permiso de lectura):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --title "New title" \
  --dry-run
```

Actualiza el título de una localización (conservando su descripción y el resto de idiomas) o elimina un idioma:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

Sustituye una pista de subtítulos no ASR existente (o añade una nueva) y actualiza la pertenencia a listas de reproducción:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --caption ko=ko-fixed.srt \
  --playlist PLnew... \
  --remove-playlist PLold...
```

Borra campos opcionales o cancela una publicación programada:

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --clear-description \
  --clear-tags
```

```bash
ytup update --video-id dQw4w9WgXcQ --privacy private
```

## Comportamiento clave

- **Solo cambian los campos especificados**: `ytup update` lee los metadatos actuales del vídeo mediante `videos.list`, combina únicamente los campos que indiques (**opciones de CLI > JSON `--meta` > valores actuales en YouTube**), envía solo las partes modificadas en una única llamada `videos.update` (50 unidades) y finaliza limpiamente (`0`) sin escribir si no hay diferencias.
- **Nunca se aplican los valores predeterminados del perfil**: `ytup defaults` solo se aplica a `ytup upload`, de modo que editar un campo nunca sobrescribe la configuración actual de un vídeo ya subido con los valores predeterminados del perfil.
- **Reutilizar un JSON con `--meta`**:
  - Cuando se indica `--video-id`, la propiedad `"video"` del archivo se ignora (incluso si ese archivo de vídeo local ya no existe).
  - Cuando no se pasan ni `--video-id` ni `--video` en la línea de comandos, `ytup` utiliza la propiedad `"video"` de `--meta` para buscar el ID de vídeo guardado en el estado de subida del perfil seleccionado.
  - Las miniaturas y subtítulos de `--meta` cuyas huellas digitales coinciden con el estado de subida guardado se omiten automáticamente. Pasa `--force-thumbnail`, o pasa `--thumbnail` o `--caption` en la línea de comandos, para forzar que se vuelvan a subir.
  - Establecer `"description": ""` o `"tags": []` en `--meta` (o pasar `--clear-description` / `--clear-tags`) borra esos campos al actualizar.
- **Las localizaciones se combinan por idioma**: actualizar el título de un idioma existente conserva su descripción en YouTube (y viceversa) y deja intactos los demás idiomas. Añadir un idioma nuevo requiere tanto título como descripción. `--remove-localization <lang>` elimina idiomas individuales, incluida la eliminación de la última localización distinta del idioma principal. Consulta [Títulos y descripciones localizados](localizations.md).
- **Subtítulos y listas de reproducción**:
  - `--caption lang=file` sustituye una pista de subtítulos subida coincidente mediante `captions.update` (450 unidades, **límite de 20 MiB**) o añade una pista nueva mediante `captions.insert` (400 unidades, límite de 100 MiB). Las pistas de subtítulos de reconocimiento automático de voz (ASR) se ignoran y nunca se sustituyen.
  - `--playlist` comprueba primero la pertenencia actual (`playlistItems.list`) y añade el vídeo únicamente a las listas en las que aún no figura (50 unidades cada una). `--remove-playlist` elimina los elementos coincidentes mediante `playlistItems.delete` (50 unidades cada uno).
- **Aviso de canal no coincidente**: si el vídeo de destino pertenece a un canal de YouTube distinto del canal con sesión iniciada en el perfil seleccionado, `ytup` muestra una advertencia (y establece `channelMismatch: true` en la salida `--json`), ya que YouTube suele rechazar las escrituras con HTTP 403. Cambia de perfil o pasa `--profile <name>` antes de aplicar cambios.
- **Cancelar una programación**: pasar `--privacy private` (o `unlisted`/`public`) sin `--publish-at` cancela una programación de publicación existente; omitir las opciones de visibilidad la conserva.
- **Permisos de mínimo privilegio**:
  - `--dry-run` solo requiere `youtube.readonly` (más `youtube.force-ssl` únicamente cuando se inspeccionan subtítulos).
  - Las actualizaciones exclusivas de miniatura requieren `youtube.readonly` y `youtube.upload`.
  - Las escrituras de metadatos, localizaciones, subtítulos y listas de reproducción requieren `youtube.force-ssl`.

Consulta [Comandos y opciones](../reference/commands.md#comando-update) para ver la tabla completa de opciones de `update`, y [Límites y cuota de la API de YouTube](../reference/limits-and-quota.md) para consultar el coste de cuota y las restricciones de YouTube (como los bloqueos de Title Test & Compare).
