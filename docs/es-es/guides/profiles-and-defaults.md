# Perfiles y valores predeterminados de subida

Gestiona varias cuentas de Google y canales de YouTube (incluidos canales de Cuenta de marca) mediante perfiles con nombre, y guarda valores predeterminados de subida reutilizables a nivel de canal para cada perfil.

## Perfiles y múltiples cuentas

Un **perfil** es un inicio de sesión con nombre que representa una cuenta de Google y un canal de YouTube. Un inicio de sesión previo de una sola cuenta se detecta automáticamente como el perfil `default` sin necesidad de migración.

### Reglas de nomenclatura

Los nombres de perfil utilizan **kebab-case** con **coincidencia que ignora mayúsculas y minúsculas** y **visualización que conserva el formato original**:

- Caracteres permitidos: letras ASCII (`a`–`z`, `A`–`Z`), dígitos (`0`–`9`) y guiones simples (`-`), hasta 64 caracteres.
- Se permiten dígitos iniciales (por ejemplo, `2nd-channel`, `work`, `matdaAIga`, `team-2026`).
- La coincidencia no distingue entre mayúsculas y minúsculas (`--profile matdaaiga` encuentra `matdaAIga`), mientras que las mayúsculas y minúsculas originales se conservan al mostrarse (`default` va siempre en minúsculas).
- `default` es simplemente el nombre sugerido para el primer perfil (y el detectado automáticamente en inicios de sesión anteriores al soporte de perfiles); se puede eliminar igual que cualquier otro perfil.
- Se rechazan los guiones iniciales o finales (`-work`, `work-`), los guiones consecutivos (`work--2`), los espacios, los separadores de ruta, los nombres de más de 64 caracteres y los nombres de dispositivo reservados del sistema operativo (`con`, `nul`, `com1`, etc.).

### Seleccionar y cambiar de perfil

La resolución de perfiles sigue este orden de precedencia:

1. `--profile <name>` en la línea de comandos
2. Variable de entorno `YTUP_PROFILE`
3. Perfil activo guardado con `ytup auth switch --profile <name>` (se establece automáticamente en el primer `ytup auth login`, o como `default` cuando existe un inicio de sesión heredado)

Comportamiento interactivo de `ytup auth login`:

- **Primer inicio de sesión (sin perfiles todavía)**: solicita un nombre de perfil (predeterminado: `default`) y lo activa.
- **Perfil activo caducado o con sesión cerrada**: vuelve a iniciar sesión directamente en el perfil activo.
- **Perfil activo ya autenticado** (sin `--profile` ni `--force`): ofrece cancelar, añadir un perfil nuevo (sugiriendo `default`, `default-1`, …) o volver a iniciar sesión. Con `--profile`, pregunta `[y/N] (N)` antes de volver a iniciar sesión.
- **Iniciar sesión en un perfil no activo**: pasa `--switch` para activarlo de inmediato; de lo contrario, un terminal interactivo pregunta `Switch active profile to '<name>'? [y/N] (N)`.

Inicia sesión, cambia de perfil e inspecciónalos:

```bash
# Primer inicio de sesión: solicita un nombre de perfil (predeterminado: 'default')
# y lo establece como activo
ytup auth login

# Inicia sesión con una segunda cuenta o un canal de Cuenta de marca
# (añade --switch para activarlo de inmediato)
ytup auth login --profile work --switch

# Cambia el perfil activo más adelante (debe existir previamente)
ytup auth switch --profile work

# Inspecciona todos los perfiles, el perfil activo o un perfil concreto
ytup auth list
ytup auth status
ytup auth status --profile work
```

Ejecuta una subida o actualización puntual en otro perfil sin cambiar el activo:

```bash
ytup upload \
  --profile work \
  --video demo.mp4 \
  --title "Work demo"
```

Cierra sesión o elimina un perfil de forma permanente:

```bash
# Cierra la sesión de un perfil o de todos los perfiles con sesión iniciada
# (conserva los valores predeterminados de subida y los archivos de cliente OAuth)
ytup auth logout --profile work
ytup auth logout --all

# Elimina permanentemente un perfil (token, valores predeterminados, progreso guardado
# y cualquier cliente OAuth específico del perfil)
ytup auth remove --profile work
```

El progreso de subida está aislado por perfil, de modo que puedes subir el mismo archivo de vídeo a varios canales sin que el segundo canal indique «Nothing to do» (nada que hacer). Para asignar a un perfil su propio proyecto de Google Cloud y su cuota, consulta [Cliente OAuth opcional por perfil](../getting-started/google-cloud-setup.md#cliente-oauth-opcional-por-perfil).

## Valores predeterminados de subida por perfil

Cada perfil puede guardar valores predeterminados reutilizables a nivel de canal para que, al cambiar de perfil, se mantengan automáticamente los ajustes habituales de ese canal.

Configura valores predeterminados para el perfil `work`:

```bash
ytup defaults set --profile work \
  --category "Science & Technology" \
  --language ko \
  --tags dotnet ai \
  --playlist "PL..." \
  --privacy unlisted \
  --made-for-kids false \
  --description-file ./channel-footer.md
```

Previsualiza, consulta o borra valores predeterminados:

```bash
# Previsualiza los cambios antes de guardarlos
ytup defaults set --profile work --privacy public --dry-run

# Consulta los valores predeterminados del perfil activo o de uno concreto
# ('show' es opcional)
ytup defaults
ytup defaults show --profile work

# Borra campos individuales o todos los valores predeterminados
ytup defaults clear --profile work --description --tags
ytup defaults clear --profile work --all
```

### Campos predeterminados admitidos

`--description` (`-d`), `--description-file` (guardado como ruta absoluta), `--tags`, `--category`, `--language`, `--playlist`, `--privacy` (`private`, `unlisted`, `public`), `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable` y `--license`.

Los campos propios de cada vídeo (`--video`, `--title`, `--localized-title`, `--localized-description`, `--localized-description-file`, `--thumbnail`, `--caption`, `--publish-at`) quedan excluidos de forma intencionada.

### Cómo funcionan los valores predeterminados

- `defaults set` combina de forma incremental con los valores predeterminados existentes y valida cada campo antes de guardarlo. Establecer `--description` sustituye cualquier `--description-file` guardado, y viceversa.
- Durante `ytup upload`, las opciones de CLI, los valores JSON de `--meta` y las preguntas interactivas prevalecen sobre los valores predeterminados del perfil campo por campo (incluidos `description` y `tags`). Consulta [Precedencia de combinación de valores](../reference/metadata-schema.md#precedencia-de-combinación-de-valores).
- En modo guiado interactivo (`ytup upload`):
  - Rechazar el editor de descripción conserva la descripción predeterminada; abrir el editor lo precarga con la descripción o el archivo de descripción predeterminado como plantilla editable.
  - Dejar las etiquetas vacías conserva las etiquetas predeterminadas.
  - La privacidad predeterminada aparece en primer lugar en el selector de visibilidad.
- Los valores predeterminados de subida por perfil se aplican **únicamente a `ytup upload`**, nunca a `ytup update`.
- `ytup auth logout` y `ytup auth logout --all` conservan los valores predeterminados; solo se eliminan con `ytup defaults clear` o `ytup auth remove`.
