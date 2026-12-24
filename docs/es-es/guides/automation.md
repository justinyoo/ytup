# Scripts y automatización

Controla `ytup` de forma fiable desde scripts de shell, pipelines de CI y agentes de programación mediante `--no-input`, `--yes`, `--dry-run` acotado, salida `--json` legible por máquina y códigos de salida predecibles.

## Ejecución no interactiva

Inspección legible por máquina y vistas previas de simulación:

```bash
ytup auth status --json
ytup validate video.json --json
```

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --dry-run --no-input --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --dry-run --no-input --json
```

Ejecución real no interactiva:

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --no-input --yes --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --no-input --yes --json
```

- `--no-input` desactiva todas las preguntas interactivas y nunca abre un navegador: la falta de valores obligatorios o de una sesión activa finaliza con el código `2` o `3`.
- Sin un terminal interactivo —o siempre que se pase `--json`—, `ytup` se niega a ejecutar operaciones destructivas o escrituras reales en YouTube salvo que pases explícitamente `--yes` (`upload`, `update`, `playlist create`/`update`/`add`/`remove`/`move`) o `--force` (`auth init` al sustituir un ID de cliente distinto, `auth remove`).
- **Comandos que aceptan `--no-input`**: `auth init`, `auth remove`, `upload`, `update` y todos los subcomandos de `playlist` (`list`, `show`, `create`, `update`, `add`, `remove`, `move`). El resto de comandos se ejecutan sin interacción cuando se pasa `--json` o cuando se lanzan sin TTY (ten en cuenta que `auth login` sigue abriendo el navegador para el consentimiento OAuth del usuario cuando hace falta iniciar sesión).

## `--dry-run` acotado

`--dry-run` está disponible en los comandos modificadores que previsualizan cambios en archivos, estado o YouTube:

- **Admitido**: `upload`, `update`, `playlist create`, `playlist update`, `playlist add`, `playlist remove`, `playlist move`, `auth init`, `auth logout`, `auth remove`, `defaults set` y `defaults clear`.
- **No admitido**: comandos de solo lectura (`auth status`, `auth list`, `defaults show`, `playlist list`, `playlist show`, `validate`, `schema`), además de `auth login` (flujo OAuth interactivo) y `auth switch` (cambio de un único puntero de perfil activo).

Garantías de red y escritura en simulación:

- `upload --dry-run`, `playlist create --dry-run` y los comandos locales `auth`/`defaults --dry-run` no requieren **inicio de sesión**, no contactan con ningún servicio externo y no escriben nada en `~/.ytup`.
- `update --dry-run` y `playlist update`/`add`/`remove`/`move --dry-run` inician sesión con permiso de lectura (`youtube.readonly`, más `youtube.force-ssl` si se inspeccionan subtítulos del vídeo) para obtener los valores actuales de YouTube y calcular el diff antes/después sin escribir nada.

## Salida `--json` legible por máquina

Todos los comandos excepto `schema` (que ya genera JSON Schema sin procesar) admiten `--json`.

- Escribe un único objeto JSON UTF-8 indentado en la **salida estándar (`stdout`)** y mantiene fuera de `stdout` las tablas de Spectre, el marcado ANSI, las preguntas y las barras de progreso.
- Cada respuesta incluye `command` (por ejemplo, `"upload"`, `"update"`, `"auth status"`) y `ok` (`true` o `false`), además de `dryRun` en los comandos que admiten `--dry-run`.
- Las propiedades opcionales nulas se omiten. Nunca se serializan valores de tokens, tokens de actualización ni secretos de cliente.
- Los errores de análisis, errores de validación y fallos en tiempo de ejecución emiten un envoltorio de error estructurado y saneado y conservan el código de salida exacto del proceso.

### Ejemplo: `ytup validate --json`

```json
{
  "command": "validate",
  "ok": true,
  "file": "/path/to/video.json",
  "issues": []
}
```

### Ejemplo: `ytup upload --dry-run --no-input --json`

```json
{
  "command": "upload",
  "ok": true,
  "dryRun": true,
  "profile": "default",
  "alreadyUploaded": false,
  "restart": false,
  "resuming": false,
  "privacy": "unlisted",
  "visibility": "Unlisted",
  "video": {
    "path": "/path/to/demo.mp4",
    "bytes": 10485760
  },
  "metadata": {
    "title": "Building AI apps with .NET",
    "descriptionCharacters": 240,
    "descriptionLines": 8,
    "tags": ["dotnet", "ai"],
    "combinedTagLength": 9,
    "tagsMaxCombinedCharacters": 500,
    "categoryId": "28",
    "category": "28 (Science & Technology)",
    "language": "en",
    "localizations": [],
    "captions": [],
    "privacy": "unlisted",
    "visibility": "Unlisted"
  },
  "steps": [
    {
      "kind": "upload",
      "title": "Upload the video as private",
      "apiCalls": "videos.insert",
      "quotaUnits": 0,
      "scope": "youtube.upload",
      "resumes": false
    },
    {
      "kind": "publish",
      "title": "Publish as unlisted",
      "apiCalls": "videos.list, videos.update",
      "quotaUnits": 51,
      "scope": "youtube.force-ssl"
    }
  ],
  "quota": {
    "units": 51,
    "dailyLimit": 10000,
    "videoInsertCalls": 1,
    "videoInsertDailyLimit": 100
  },
  "authorization": {
    "signedIn": true,
    "requiredScopes": ["youtube.force-ssl", "youtube.upload"],
    "grantedScopes": ["email", "openid", "youtube.force-ssl"],
    "missingScopes": []
  }
}
```

### Ejemplo: respuesta de error estructurada

Cuando un comando falla con `--json`, `stdout` contiene un envoltorio de error saneado (`ok: false`) y el proceso finaliza con el [código de salida](../reference/commands.md#códigos-de-salida) correspondiente:

```json
{
  "command": "upload",
  "ok": false,
  "exitCode": 2,
  "error": "Title must be at most 100 characters.",
  "hint": "Run 'ytup --help' for usage.",
  "issues": [
    {
      "severity": "error",
      "field": "title",
      "message": "Title must be at most 100 characters."
    }
  ]
}
```

Los fallos de subida o actualización en tiempo de ejecución también pueden rellenar `videoId` y `step` para que los scripts registren el vídeo privado subido parcialmente y programen una reanudación.

## Códigos de salida

| Código de salida | Significado | Acción habitual en scripts |
| --- | --- | --- |
| `0` | Éxito, incluidos `--dry-run`, «ya subido» y «sin cambios que aplicar». | Continuar. |
| `1` | Fallo de subida, actualización o API, o confirmación rechazada. | Inspecciona `error`/`step`/`videoId`; corrige el problema y vuelve a ejecutar para reanudar. |
| `2` | Metadatos u opciones no válidos, valor obligatorio ausente o falta `--yes`/`--force`. | Corrige `issues` o añade una opción de confirmación explícita. |
| `3` | Se requiere inicio de sesión o este ha fallado (incluida la caducidad de 7 días de tokens en Pruebas). | Vuelve a autenticarte con `ytup auth login`. |
| `130` | Cancelado con Ctrl+C / SIGTERM. | Es seguro volver a ejecutarlo más adelante para reanudar. |

## Variables de entorno

- `YTUP_HOME`: ruta absoluta que sustituye a `~/.ytup` (útil para espacios de trabajo de CI aislados o pruebas).
- `YTUP_PROFILE`: prevalece sobre el perfil activo en la shell actual.
- `YTUP_CLIENT_SECRET`: prevalece sobre la ruta del archivo OAuth `client_secret.json`.

Para la integración con agentes de programación de IA, consulta [Uso con agentes de IA](ai-agent-skills.md).
