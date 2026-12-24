# Descripción general de la arquitectura

Objetivos de diseño, estructura del repositorio, flujos de subida y actualización, cancelación, estado de reanudación, detalles internos de la automatización legible por máquina y cobertura de pruebas de `ytup`.

## Objetivos y alcance

`ytup` es una herramienta de línea de comandos en .NET 11 (distribuida tanto como herramienta global de .NET como en forma de paquete npm con binario nativo para Node.js, acompañada de skills de agentes de IA) para subir, actualizar y publicar vídeos de YouTube desde el terminal.

Objetivos principales de diseño:

- Subir, adjuntar miniatura, subtítulos y lista de reproducción, y publicar o programar en un único comando.
- Mantener los vídeos en **privado** hasta que todos los pasos previos se completen con éxito.
- Reanudar desde el paso fallido o interrumpido al volver a ejecutar el comando, de forma aislada por perfil de cuenta/canal.
- Editar vídeos ya subidos de manera segura mediante diffs de lectura-combinación-escritura (`ytup update`) sin sobrescribir campos no relacionados.
- Validar localmente frente a los límites de YouTube antes de gastar cuota de la API.
- Admitir tanto flujos humanos (preguntas interactivas, opciones de CLI, metadatos JSON) como automatización mediante scripts y agentes (`--no-input`, `--yes`, `--dry-run` acotado, `--json`).
- Evitar las vulnerabilidades de OAuth, almacenamiento de tokens y gestión de archivos detectadas en herramientas equivalentes (consulta [Diseño de seguridad](security.md)).

Quedan fuera de alcance: un servidor MCP, la sustitución del archivo multimedia de un vídeo ya subido, pantallas finales, tarjetas, pistas de audio dobladas (multilingües), miniaturas por idioma y etiquetas por idioma (consulta [Funciones no admitidas por la YouTube Data API v3 pública](../reference/limits-and-quota.md#funciones-no-admitidas-por-la-youtube-data-api-v3-pública)).

## Arquitectura del repositorio

```mermaid
flowchart TB
    subgraph Agents["Skills de agentes de IA - skills/"]
        Skills["ytup-setup, ytup-prepare, ytup-upload, ytup-update"]
        Manifests["Manifiestos de plugin y marketplace multiagente"]
    end
    subgraph Npm["Distribución npm - npm/"]
        Launcher["Lanzador Node.js ytup.js"]
    end
    subgraph Cli["YouTubeUpload.Cli - dotnet tool"]
        Cmd["Comandos System.CommandLine"]
        Ui["Preguntas, tablas y progreso con Spectre.Console"]
        JsonOut["DTOs --json generados en compilación"]
    end
    subgraph Core["YouTubeUpload.Core"]
        Meta["Metadata: modelo, contexto JSON, esquema, combinación y validación"]
        Prof["Profiles: nombres, configuración, identidad y valores predeterminados"]
        Up["Upload: planificador, orquestador, almacén de estado, IYouTubeClient"]
        Upd["Update: parche, validador, planificador y orquestador"]
        Sec["Security: rutas de la app, archivos protegidos, InputFileGuard y redactor"]
        Auth["Auth: Google OAuth, almacén de tokens, secretos de cliente"]
        Api["Api: GoogleYouTubeClient"]
    end
    Skills --> Launcher
    Skills --> Cmd
    Launcher --> Cmd
    Cmd --> Ui
    Cmd --> JsonOut
    Cmd --> Meta
    Cmd --> Prof
    Cmd --> Up
    Cmd --> Upd
    Cmd --> Auth
    Upd --> Up
    Upd --> Meta
    Upd --> Sec
    Up --> Sec
    Prof --> Sec
    Auth --> Prof
    Auth --> Sec
    Api --> Up
```

- **`src/YouTubeUpload.Core`**: modelos de metadatos (`VideoMetadata`, `PlaylistMetadata`), contexto de generación de código fuente System.Text.Json y exportador de JSON Schema, análisis de referencias de vídeos y listas de reproducción, combinación y validación, nomenclatura/configuración/almacenamiento de valores predeterminados de perfiles, planificadores y orquestadores de subida, actualización y listas de reproducción (`Playlists/`), `IYouTubeClient` y `GoogleYouTubeClient`, OAuth y primitivas de seguridad.
- **`src/YouTubeUpload.Cli`**: comandos System.CommandLine (`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), preguntas interactivas y renderizadores de Spectre.Console, modelos de salida `--json` generados en compilación (`CliJsonModels.cs` / `CliJsonContext.cs`) y empaquetado de `.NET tool`.
- **`npm/`**: lanzador Node.js sin dependencias (`@ytup/cli`) y scripts de empaquetado y pruebas rápidas que reutilizan los seis binarios RID autocontenidos generados por `YouTubeUpload.Cli` (consulta [Distribución y publicación](distribution-and-release.md)).
- **`skills/`** y manifiestos de plugin en raíz: cuatro Agent Skills autocontenidas (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`), referencias, evaluaciones de capacidad Vally y manifiestos de marketplace/plugin para múltiples agentes.
- **`website/`**: sitio web estático de documentación en Astro + Starlight desplegado en GitHub Pages. Un cargador personalizado de Content Layer (`website/src/loaders/ytupDocsLoader.ts`) lee `docs/` directamente como única fuente de verdad y transforma enlaces relativos, cuadros informativos, pestañas sincronizadas de instalación/shell, diagramas Mermaid y contenedores desplazables para tablas, mientras `sync-assets.mjs` publica `/schemas/ytup.schema.json` y `/schemas/ytup-playlist.schema.json`, y `starlight-llms-txt` genera `/llms*.txt`.
- **`tests/YouTubeUpload.Tests`**, **`npm/tests/`**, **`tests/skills/`** y **`website/tests/`**: suites automatizadas sin conexión para .NET y Node.js.

### Identidad única de la herramienta (`AppName`)

El nombre de la herramienta, `ytup`, se define una única vez como `AppName` en [`Directory.Build.props`](../../../Directory.Build.props) y se expone al código mediante metadatos del ensamblado (`AppInfo`). Controla:

- el ID del paquete NuGet, `ToolCommandName` y el nombre del ensamblado CLI (`ytup.exe` / `ytup.dll`);
- el nombre del comando en las líneas de uso de `--help` y en las indicaciones prácticas (`"Run 'ytup auth login'"`);
- la carpeta de configuración `~/.ytup` y el prefijo de las variables de entorno (`YTUP_HOME`, `YTUP_CLIENT_SECRET`, `YTUP_PROFILE`);
- los nombres de los archivos de esquema (`ytup.schema.json`, `ytup-playlist.schema.json`), la entropía DPAPI en Windows y el nombre de aplicación del cliente de API.

`ytup` estaba disponible en NuGet, PyPI, crates.io y Homebrew en diciembre de 2026; en npm, el filtro de similitud del lado del servidor bloquea el nombre `ytup` sin ámbito, por lo que el paquete npm se publica como `@ytup/cli` y sigue exponiendo el comando `ytup`. Cambiar `AppName` desplaza la carpeta de configuración y modifica la entropía DPAPI, lo que deja ilegibles los inicios de sesión y el progreso guardado existentes.

### Modelo de metadatos, esquema y datos de ejemplo

- `VideoMetadata` y `PlaylistMetadata` son registros C# deserializados mediante generación de código fuente de System.Text.Json. Sus esquemas JSON se generan a partir de los mismos registros con `System.Text.Json.Schema.JsonSchemaExporter`, anotados con descripciones y límites de YouTube, y guardados en el repositorio como [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) y [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json). `SchemaTests` falla si cualquiera de los dos archivos confirmados se desincroniza de su modelo.
- [`samples/video.json`](../../../samples/video.json) ofrece un conjunto de prueba local completo para simulación de subida (vídeo de prueba de 10 segundos, `description.md`, `description-ko.md`, localización en coreano, miniatura de 1280×720, subtítulos en inglés y coreano y sin programación con caducidad), y [`samples/playlist.json`](../../../samples/playlist.json) ofrece un conjunto de prueba local para simulación de listas de reproducción que reutiliza los archivos de descripción en inglés y coreano. El vídeo se generó con el patrón `testsrc2` de ffmpeg y un tono de 440 Hz:

  ```bash
  ffmpeg \
    -f lavfi -i testsrc2=size=1280x720:rate=30 \
    -f lavfi -i sine=frequency=440:sample_rate=48000 \
    -t 10 \
    -c:v libx264 -pix_fmt yuv420p \
    -c:a aac -b:a 128k \
    -movflags +faststart \
    video.mp4
  ```

## Flujo de subida

```mermaid
flowchart LR
    A["Validar"] --> B["Resumen + confirmar"]
    B --> C["Autorizar ámbitos"]
    C --> D["Subir como privado<br/>reanudable"]
    D --> E["Miniatura"]
    E --> F["Subtítulos"]
    F --> G["Lista de reproducción"]
    G --> H{"Publicar"}
    H -->|"public/unlisted"| I["videos.update privacidad"]
    H -->|"programado"| J["videos.update private + publishAt"]
    H -->|"private"| K["Sin cambios"]
```

1. **Validar** los metadatos combinados localmente (consulta [Límites y cuota de la API de YouTube](../reference/limits-and-quota.md)).
2. **Planificar**: calcula los pasos restantes frente al progreso guardado, los ámbitos OAuth necesarios y el coste de cuota; muestra el resumen y solicita confirmación (`--yes` omite la confirmación; las ejecuciones no interactivas sin `--yes` se niegan a subir).
3. **Subir** mediante `videos.insert` como subida reanudable en fragmentos de 8 MB (tiempo de espera de 10 minutos por fragmento), siempre con `privacyStatus: private`. Envía `part=snippet,status` por defecto, o `part=snippet,status,localizations` cuando `localizations` no está vacío, sin llamadas adicionales a la API.
4. **Miniatura** mediante `thumbnails.set`.
5. **Subtítulos** mediante `captions.insert`, una llamada por pista.
6. **Lista de reproducción** mediante `playlistItems.insert`.
7. **Publicar**: para `public` o `unlisted`, obtiene el estado actual con `videos.list` y llama a `videos.update` con la nueva privacidad; para una programación, envía `private` más `publishAt` (volviendo a comprobar que la fecha y hora siguen estando en el futuro); para `private`, no envía nada.
8. Imprime la URL de visualización y la URL de YouTube Studio (o emite JSON con `--json`).

Cualquier fallo detiene la ejecución antes del paso de publicación para que el vídeo permanezca privado.

### Preservación de campos de estado

`videos.update` sustituye toda la sección `status` y restablece los campos mutables omitidos. Por tanto, el paso de publicación copia cada campo mutable (`embeddable`, `license`, `publicStatsViewable`, `selfDeclaredMadeForKids`, `containsSyntheticMedia`) desde `videos.list` y sobrescribe únicamente lo especificado. En `videos.insert`, solo se envían los campos definidos para que los booleanos sin establecer permanezcan ausentes. `madeForKids` es de solo lectura y nunca se envía. `publishAt` se formatea en UTC RFC 3339 (`2028-01-15T00:00:00Z`) porque, de lo contrario, la biblioteca cliente de Google serializa desplazamientos como `+09`.

### Estado de reanudación y aislamiento por perfil

El progreso se guarda tras cada paso en `~/.ytup` —nunca junto al vídeo—, ya que puede contener el URI de sesión de subida reanudable, que actúa como credencial al portador. Los archivos de estado emplean la misma protección que los tokens OAuth (consulta [Almacenamiento de tokens y estado](security.md#almacenamiento-de-tokens-y-estado)):

- El perfil `default` conserva `~/.ytup/state/` y la clave SHA-256 heredada de `(ruta canónica, tamaño, última fecha de modificación)` para que el estado anterior a la existencia de perfiles se reanude sin migración.
- Los demás perfiles almacenan el estado en `~/.ytup/profiles/<name>/state/` incorporando el nombre de perfil normalizado en la clave, lo que permite subir el mismo archivo de vídeo a varios canales de forma independiente.
- Modificar el archivo de vídeo cambia su clave e inicia una subida nueva.
- Las subidas interrumpidas se reanudan desde su URI de sesión guardado (iniciando una subida nueva si la sesión caducó). Los pasos completados se omiten; las miniaturas se vuelven a subir cuando cambia el archivo; las pistas de subtítulos se identifican por `(idioma, nombre)`; la publicación se vuelve a ejecutar si cambia la visibilidad o la programación objetivo.
- `--restart` ignora el progreso guardado y lo elimina únicamente justo antes de iniciar la subida real, de modo que `--restart --dry-run` o una confirmación rechazada lo conservan.
- `UploadState` registra hashes por campo (`title`, `description`, `tags`, `localizations`) además de los valores aplicados de `category`, `language`, indicadores de estado y huellas digitales de archivos de subtítulos (`AppliedMetadataState`). Volver a ejecutar `ytup upload` tras editar cualquiera de esos campos muestra una advertencia con un comando `ytup update` listo para ejecutar (los archivos de estado antiguos sin hashes registrados no generan falsas advertencias).

## Flujo de actualización

`ytup update` edita un vídeo ya subido mediante un flujo de 5 fases de lectura-combinación-escritura:

1. **Resolución del destino**: resuelve `--video-id` (ID de 11 caracteres o URL de YouTube compatible), `--video <file>` (mediante `UploadState` guardado), el campo `video` de `--meta` (ignorado cuando se especifica `--video-id`) o una pregunta interactiva.
2. **Precedencia**: **opciones de CLI > JSON `--meta` > valores actuales en YouTube** (o **selección interactiva de campos > valores actuales en YouTube**). Los valores predeterminados de subida del perfil (`ytup defaults`) se omiten intencionadamente para que las ediciones de un único campo nunca sobrescriban los metadatos existentes del vídeo.
3. **Fase 1 — Lectura (mínimo privilegio)**: conecta con `youtube.readonly` (satisfecho por `youtube.force-ssl`) y llama a `videos.list(part=snippet,status,localizations)`. Emite una advertencia `channelMismatch` si el canal del vídeo difiere del canal almacenado en caché del perfil activo. Cuando no se pasan ediciones en modo interactivo, muestra los valores actuales y abre `MultiSelectionPrompt` (`PromptAsync`) de Spectre precargado con los valores actuales. `captions.list` (`youtube.force-ssl`) y `playlistItems.list` (`youtube.readonly`) se ejecutan bajo demanda solo cuando el parche final los necesita.
4. **Combinación y diff**:
   - **`snippet`**: conserva `title`, `categoryId`, `description`, `tags`, `defaultLanguage` y `defaultAudioLanguage` para que YouTube no restablezca `defaultAudioLanguage` a `en-US`. `--clear-description`/`--clear-tags` (o `""`/`[]` en `--meta`) borran los campos opcionales.
   - **`status`**: conserva los campos mutables y envía siempre el `privacyStatus` actual para que los vídeos marcados como privados obligatoriamente o solo para miembros no fallen con `403 forbiddenPrivacySetting`. Establecer `--privacy` sin `--publish-at` cancela una programación existente.
   - **`localizations`**: combina por idioma sin distinguir mayúsculas/minúsculas. Al eliminar la última localización distinta del idioma principal, envía un mapa que solo contiene la entrada del idioma predeterminado porque YouTube ignora un mapa vacío `{}`.
   - **Partes mínimas**: envía únicamente las partes modificadas en una sola llamada `videos.update` (50 unidades), o sale limpiamente (`isNoOp: true`) si no hay cambios.
   - **Miniatura, subtítulos y listas de reproducción**: omite las miniaturas y subtítulos de `--meta` sin cambios cuyas huellas coinciden con el estado guardado (anulado por opciones de CLI o `--force-thumbnail`); sustituye pistas de subtítulos no ASR coincidentes con `captions.update` (aplicando 20 MiB) o añade pistas nuevas con `captions.insert`; elimina duplicados al añadir a listas de reproducción mediante `playlistItems.list` y retira los elementos coincidentes con `--remove-playlist`.
5. **Resumen, `--dry-run`, confirmación y Fase 2 — Escritura**: renderiza un diff antes/después, la estimación de cuota de lectura + escritura y el estado de permisos. `--dry-run` se detiene antes de escribir. Antes de aplicar escrituras, `ytup` amplía los ámbitos solo si se necesitan más permisos que los del cliente de lectura (`youtube.upload` solo para miniatura; `youtube.force-ssl` para metadatos, subtítulos o listas de reproducción) y después sincroniza cualquier `UploadState` local coincidente.

## Perfiles, preguntas interactivas y cancelación

### Modelo de almacenamiento de perfiles

- Los nombres de perfil siguen un kebab-case insensible a mayúsculas/minúsculas y conservador del formato (`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`, máx. 64 caracteres, nombres de dispositivo reservados del SO rechazados). Las rutas de almacenamiento, las claves de tokens y las claves de estado de subida usan la clave canónica en minúsculas, mientras que `profile.json` conserva las mayúsculas y minúsculas introducidas por el usuario (`default` siempre va en minúsculas).
- El perfil activo reside en `~/.ytup/config.json`; la identidad almacenada en caché por perfil (`accountEmail`, `channelId`, `channelTitle`, `channelHandle`) y los valores predeterminados de subida residen en `~/.ytup/profiles/<name>/profile.json`. Las lecturas nunca crean directorios ni archivos, lo que preserva la garantía de cero escrituras para `--dry-run` y `auth status`.

### Seguridad y comportamiento de espera del editor de descripción

El editor interactivo de descripción resuelve `$VISUAL`, luego `$EDITOR` y después el Bloc de notas en Windows (`nano` y luego `vi` en el resto de plataformas). Los archivos temporales se crean en el directorio temporal del usuario y se borran después. Para evitar el secuestro de binarios locales (como un `cmd.exe` o `notepad.exe` plantado en el directorio de un proyecto), el Bloc de notas y `cmd.exe` se inician por ruta absoluta del sistema con `NoDefaultCurrentDirectoryInExePath`, y `nano`/`vi` se resuelven únicamente a partir de entradas absolutas de `PATH`. Si el editor finaliza en menos de 2 segundos (por ejemplo, VS Code sin `--wait` o el Bloc de notas con pestañas), `ytup` espera a que se pulse Intro antes de leer el archivo.

### Cancelación (`ConsoleCancellation`)

Ctrl+C y SIGTERM cancelan preguntas interactivas, esperas del editor, esperas de inicio de sesión en el navegador y llamadas a la API a través de un `CancellationToken` compartido, restauran el cursor del terminal y salen limpiamente con el código `130` (e imprimen una indicación de reanudación si ya comenzó una subida). Una segunda pulsación de Ctrl+C dentro de los 500 ms siguientes se filtra; una pulsación posterior finaliza de inmediato.

- `ConsoleCancellation` usa `PosixSignalRegistration`; el gestor de terminación integrado de System.CommandLine está deshabilitado (`ProcessTerminationTimeout = null`) porque una segunda señal durante la ejecución de un comando provoca una excepción no controlada.
- Todas las preguntas interactivas usan `PromptAsync(prompt, cancellationToken)` de Spectre.Console porque el `Prompt` síncrono bloquea su hilo y no puede cancelarse.
- En Windows, el editor de descripción se inicia en su propio grupo de procesos para que Ctrl+C no active la pregunta `"Terminate batch job (Y/N)?"` de `cmd.exe` en editores lanzados por script por lotes como `code.cmd`.

## Salida `--json` legible por máquina y `--dry-run` acotado

- **`--dry-run` acotado**: se incorpora únicamente en los comandos modificadores que previsualizan cambios en archivos, estado o YouTube (`upload`, `update`, `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`) y se omite en los comandos de solo lectura (`auth status`, `auth list`, `defaults show`, `validate`, `schema`), `auth login` y `auth switch`. Los auxiliares de inspección no modificadores del núcleo (`PrivateFile.PreviewRemoveGroupAndOtherAccess`, `ClientSecretsInstaller.InspectPermissions`, `ClientSecretsInstaller.PreviewInvalidatedSignIns`, `ProfileStore.PreviewDeleteProfile`, `ProtectedTokenDataStore.CountAll`/`CountOrphans`) garantizan que las vistas previas de simulación y las modificaciones reales compartan exactamente la misma lógica sin tocar `~/.ytup` ni llamar a Google.
- **Salida `--json` legible por máquina**: compatible con todos los comandos excepto `schema`. Registros DTO tipados (`src/YouTubeUpload.Cli/Json/CliJsonModels.cs`) se serializan mediante `CliJsonContext` generado en compilación (camelCase, `WhenWritingNull`, indentado) directamente hacia `CliEnvironment.Output` (`stdout`), lo que mantiene fuera de `stdout` las tablas de Spectre, preguntas y barras de progreso. Los errores de análisis y excepciones emiten un envoltorio saneado `CliJsonErrorResponse` (`command`, `ok: false`, `exitCode`, `error`, más `hint`/`videoId`/`step`/`issues` opcionales) y conservan los códigos de salida exactos (`0`, `1`, `2`, `3`, `130`). Los secretos y tokens nunca forman parte de ningún DTO JSON.

## Pruebas

Todas las pruebas automatizadas se ejecutan por completo sin conexión contra implementaciones simuladas; ninguna prueba inicia sesión ni contacta con YouTube:

- **`.NET` (`dotnet test`, xUnit v3 sobre Microsoft.Testing.Platform mediante `global.json`)**: cubre análisis JSON y resolución de rutas relativas, precedencia de combinación, todas las reglas de validación, desincronización de esquema (`SchemaTests`), planificación y satisfacción de ámbitos, orden de pasos/diff/reanudación/preservación de estado de `UploadOrchestrator` y `UpdateOrchestrator` contra un `IYouTubeClient` simulado, almacén protegido de tokens, nomenclatura de perfiles y resolución con conservación de mayúsculas, aislamiento de tokens/estado/cliente por perfil, identidad en caché, `ytup defaults`, endurecimiento de permisos en `auth init` e invalidación selectiva de tokens, `InputFileGuard` (puntos y espacios finales, nombres 8.3, junctions, enlaces simbólicos, enlaces duros, archivos de perfil), verificación de `state` de OAuth y estructura PKCE, ocultación de secretos, comprobaciones de README e iconos de paquetes (`PackageReadmeTests`, `PackageIconTests`, `NpmPackageTests`) y ejecuciones CLI de extremo a extremo que incluyen `auth`, `defaults`, `upload`, `update`, `--json`, `--dry-run` acotado, preguntas guiadas, códigos de salida y cancelación.
- **Lanzador npm (`node --test "npm/tests/*.test.mjs"`)**: cubre la resolución de plataforma/libc, diagnósticos por dependencia opcional ausente, reenvío de códigos de salida y manejo de señales.
- **Skills de agentes de IA (`node --test "tests/skills/*.test.mjs"` + Vally)**: cubre paridad de manifiestos entre agentes, sincronización de versiones (`sync-skill-versions.mjs`), validación estricta de bloques PNG 1024×1024, contratos de flujo/seguridad por skill, resolución de enlaces relativos, comprobación estática de especificación y referencias de Vally (`.github/scripts/lint-skills.mjs`) y validación estricta de evaluaciones de capacidad Vally (`skills/*/evals/*/eval.yaml`).
- **Sitio web de documentación (`website/`)**: `npm --prefix website test` verifica las transformaciones de enlaces, cuadros informativos, pestañas, Mermaid y tablas en Markdown, así como la selección de tipografía por idioma; `astro check` valida tipos de TypeScript/Astro; `verify-build.mjs` comprueba todas las rutas generadas, redirecciones de sección, paridad byte a byte del esquema alojado, salidas `/llms*.txt`, renderizado exclusivamente en tema claro, aislamiento de fuentes y anclas internas de encabezados.

CI ejecuta las suites de .NET y npm en Windows, macOS y Ubuntu junto con pruebas rápidas de paquetes NuGet y npm empaquetados en los 3 sistemas operativos; el inicio de sesión real en navegador y las subidas reales a YouTube siguen siendo una verificación manual de extremo a extremo.
