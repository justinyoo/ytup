# <img src="assets/icon.svg" alt="" width="32" height="32" align="absmiddle" /> ytup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | Español | [Português (Brasil)](README.pt-br.md)

[![Versión en npm](https://img.shields.io/npm/v/%40ytup%2Fcli?logo=npm&label=npm)](https://www.npmjs.com/package/@ytup/cli)
[![Descargas en npm](https://img.shields.io/npm/d18m/%40ytup%2Fcli?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/@ytup/cli)
[![Versión en NuGet](https://img.shields.io/nuget/v/ytup?logo=nuget&label=NuGet)](https://www.nuget.org/packages/ytup)
[![Descargas en NuGet](https://img.shields.io/nuget/dt/ytup?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/ytup)
[![Estrellas en GitHub](https://img.shields.io/github/stars/justinyoo/ytup?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/ytup)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

`ytup` es una herramienta de línea de comandos en .NET 11 que sube, actualiza y publica vídeos de YouTube desde el terminal, sin tener que hacer clic por YouTube Studio. Puedes utilizarla de tres formas:

- **Interactiva**: ejecuta `ytup upload` o `ytup update` y responde a las preguntas interactivas. La descripción se abre en tu editor.
- **Opciones**: pasa el título, las etiquetas, las localizaciones, la miniatura, los subtítulos, la lista de reproducción y la privacidad o programación directamente en la línea de comandos.
- **Metadatos JSON**: guarda los metadatos en un archivo JSON con autocompletado y validación respaldados por un esquema en VS Code.

Cada subida se valida primero frente a los límites de YouTube, se sube como **privado**, recibe después su miniatura, subtítulos y lista de reproducción, y solo entonces pasa a ser público u oculto (o queda programada). Si falla algún paso, el vídeo permanece privado y, al ejecutar de nuevo el mismo comando, el proceso se reanuda donde se detuvo, incluso tras una subida interrumpida. También puedes editar vídeos ya subidos con `ytup update`, y gestionar varias cuentas de Google y canales de YouTube mediante **perfiles** con nombre (`auth login --profile`, `auth switch --profile`, `auth list`) y valores predeterminados de subida por perfil (`ytup defaults`).

## Enlaces rápidos de documentación

- [Sitio web de documentación](https://justinyoo.github.io/ytup/es-es/) — sitio Astro Starlight con buscador, pestañas de instalación sincronizadas, [JSON Schema alojado](https://justinyoo.github.io/ytup/schemas/ytup.schema.json) y [`/llms.txt`](https://justinyoo.github.io/ytup/llms.txt)
- [Índice de documentación](docs/es-es/README.md) — índice Diátaxis completo en GitHub (Primeros pasos, Guías, Referencia, Arquitectura)
- [Configuración de Google Cloud](docs/es-es/getting-started/google-cloud-setup.md) — crea e instala tu cliente OAuth, soluciona problemas de inicio de sesión o revoca el acceso
- [Comandos y opciones](docs/es-es/reference/commands.md) — tablas de opciones por comando (`auth`, `defaults`, `upload`, `update`, `validate`, `schema`), opciones comunes, variables de entorno y códigos de salida
- [Scripts y automatización](docs/es-es/guides/automation.md) — ejemplos con `--no-input`, `--yes`, `--dry-run` acotado y salida `--json` legible por máquina
- [Uso con agentes de IA](docs/es-es/guides/ai-agent-skills.md) — instala y utiliza las skills de agentes de IA de `ytup` en GitHub Copilot CLI, Claude Code, Codex, Cursor y Gemini CLI
- [Arquitectura y seguridad](docs/es-es/architecture/overview.md) — diseño del repositorio, flujos de subida y actualización, [diseño de seguridad](docs/es-es/architecture/security.md) y [pipeline de publicación](docs/es-es/architecture/distribution-and-release.md)
- [Contribuir](CONTRIBUTING.md) — compilación, pruebas, empaquetado, archivos de bloqueo, comprobación de skills y regeneración del esquema

## Requisitos

- **Entorno de ejecución (elige uno)**:
  - [Node.js 22 LTS](https://nodejs.org/) o posterior (para npm): funciona en Windows, macOS y Linux basado en glibc como Debian o Ubuntu (`x64`/`arm64`).
  - [.NET 10 SDK](https://dotnet.microsoft.com/download) o posterior (para NuGet): los paquetes específicos de cada plataforma (`x64`/`arm64` en Windows, macOS y Linux basado en glibc) son autocontenidos, por lo que no se necesita un runtime de .NET 11 independiente. Otras plataformas, incluido Alpine Linux (musl), utilizan el paquete alternativo dependiente del framework y requieren el runtime de .NET 11 o posterior.
- Compilar desde el código fuente requiere el .NET 11 SDK.
- Una cuenta de Google con un canal de YouTube y un proyecto de Google Cloud bajo tu control (consulta [Configuración de Google Cloud](docs/es-es/getting-started/google-cloud-setup.md)).

## Instalación

### Mediante npm (Node.js 22+)

Instala `@ytup/cli` de forma global desde [npmjs.com](https://www.npmjs.com/package/@ytup/cli) para disponer del comando `ytup`:

```bash
npm install --global @ytup/cli
ytup --help
```

- Para actualizar, ejecuta `npm update --global @ytup/cli`. Para desinstalar, ejecuta `npm uninstall --global @ytup/cli`.
- Para ejecutar sin instalar, usa `npx -y @ytup/cli --help` (consulta [Ejecutar sin instalar](docs/es-es/getting-started/installation.md#ejecutar-sin-instalar)).
- npm instala únicamente el binario nativo autocontenido para tu sistema operativo y CPU mediante `optionalDependencies` (`@ytup/*`), sin ejecutar ningún script `postinstall`.

### Mediante .NET (.NET 10 SDK+)

Instala `ytup` como herramienta global de .NET desde [nuget.org](https://www.nuget.org/packages/ytup):

```bash
dotnet tool install --global ytup
ytup --help
```

- Para actualizar, ejecuta `dotnet tool update --global ytup`. Para desinstalar la herramienta, ejecuta `dotnet tool uninstall --global ytup`.
- Para ejecutar sin instalar (.NET 10 SDK o posterior), usa `dnx ytup -- --help` (consulta [Ejecutar sin instalar](docs/es-es/getting-started/installation.md#ejecutar-sin-instalar)).
- Si la shell no encuentra `ytup`, abre un terminal nuevo y comprueba que `~/.dotnet/tools` figura en tu `PATH`.
- Para probar una compilación local desde un clon en lugar de nuget.org, empaqueta y ejecuta con `dnx ytup --source ./artifacts/packages --prerelease -- --help` (consulta [Contribuir](CONTRIBUTING.md) para las pruebas rápidas locales de `dotnet tool` y npm).

Ambos métodos de instalación comparten la misma carpeta de configuración (`~/.ytup`), de modo que los inicios de sesión, perfiles, valores predeterminados de subida y el progreso guardado se conservan automáticamente. Si están instalados los dos, el orden de `PATH` determina qué `ytup` se ejecuta.

## Inicio rápido

```bash
# Prueba primero el ejemplo: no requiere configuración de Google ni iniciar sesión
ytup upload --meta samples/video.json --dry-run

# Una sola vez: crea un cliente OAuth de aplicación de escritorio (docs/es-es/getting-started/google-cloud-setup.md) y después ejecuta
ytup auth init
ytup auth login

# Sube tu propio vídeo; ytup te preguntará el resto
ytup upload --video my-video.mp4

# Edita los metadatos, localizaciones, miniatura, subtítulos, listas de reproducción o visibilidad de un vídeo ya subido
ytup update --video-id https://youtu.be/<video-id> --title "Updated title" --dry-run
```

- `upload --dry-run` no necesita ni el secreto de cliente ni haber iniciado sesión: con un `YTUP_HOME` vacío, muestra el plan, finaliza con código `0` y no escribe nada en la carpeta de configuración. En cambio, `update --dry-run` inicia sesión para leer los valores actuales del vídeo antes de mostrar el diff. Los comandos modificadores de `auth` (`init`, `logout`, `remove`) y `defaults` (`set`, `clear`) también admiten `--dry-run`, y los flujos con scripts o agentes pueden pasar `--json` para obtener una salida legible por máquina (consulta [Scripts y automatización](docs/es-es/guides/automation.md)).
- El paso `ytup upload --video my-video.mp4` sube tu propio vídeo de forma interactiva en lugar del archivo de ejemplo. El ejemplo configura una miniatura personalizada, lo que requiere un [canal verificado](https://www.youtube.com/verify); en un canal no verificado, la ejecución se detiene en el paso de la miniatura y deja el vídeo en privado.

## Skills de agentes de IA

`ytup` incluye cuatro skills especializadas de agentes de IA en [`skills/`](skills/) que guían a los agentes de programación durante la configuración de OAuth y perfiles, la redacción local de metadatos, las subidas seguras con puerta de simulación y las actualizaciones de vídeos publicados mediante `--no-input`, `--dry-run` y `--json`.

| Skill | Descripción |
| --- | --- |
| [`ytup-setup`](skills/ytup-setup/README.es-es.md) | Detecta o instala `ytup`, guía la configuración de OAuth de escritorio en Google Cloud, gestiona perfiles y valores predeterminados de subida por perfil y resuelve problemas de autenticación. |
| [`ytup-prepare`](skills/ytup-prepare/README.es-es.md) | Redacta y valida `video.json`, `description*.md`, capítulos, etiquetas, subtítulos y `localizations` multilingües en local con cuota cero de la API. |
| [`ytup-upload`](skills/ytup-upload/README.es-es.md) | Comprueba el perfil y el canal de destino, previsualiza `upload --dry-run --json`, solicita aprobación explícita y sube, programa o reanuda vídeos. |
| [`ytup-update`](skills/ytup-update/README.es-es.md) | Previsualiza el diff antes/después y la cuota con `update --dry-run --json`, solicita aprobación explícita y edita vídeos de YouTube ya subidos. |

### Instalar con GitHub Copilot CLI

Añade este repositorio como marketplace e instala el plugin completo de la colección `ytup`:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

También puedes explorar e instalar un plugin de skill individual (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`):

```sh
copilot plugin marketplace browse ytup
copilot plugin install ytup-prepare@ytup
```

Elige la colección completa (`ytup@ytup`) o bien plugins individuales para evitar instalaciones duplicadas. Para `npx skills`, copias locales e instalación nativa en **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor** y **Gemini CLI**, consulta [Uso con agentes de IA](docs/es-es/guides/ai-agent-skills.md).

## Seguridad

- **OAuth y mínimo privilegio**: utiliza un cliente de aplicación de escritorio con PKCE (S256), una redirección loopback en `127.0.0.1` con verificación de `state` y un tiempo de espera de 5 minutos. De forma predeterminada, `auth login` solicita `youtube.force-ssl`, `openid` y `email` para que las subidas, la visualización del canal, los subtítulos, las listas de reproducción y la publicación funcionen con un único inicio de sesión. Pasa `--upload-only` para solicitar solo `youtube.upload`, `youtube.readonly`, `openid` y `email` para subidas privadas y miniaturas. `ytup` nunca solicita `youtube` ni `youtubepartner`.
- **Protección de tokens y archivos**: los tokens, el progreso de subida, la configuración de perfiles y `client_secret.json` se guardan en `~/.ytup` (DPAPI en Windows; permisos `0600` dentro de una carpeta `0700` en el resto de plataformas). Nunca se imprimen secretos, ni siquiera con `--verbose`, y los archivos de entrada se validan mediante listas de extensiones permitidas por tipo y contra la carpeta de configuración.
- Consulta [Diseño de seguridad](docs/es-es/architecture/security.md) para más detalles y [Revocar el acceso](docs/es-es/getting-started/google-cloud-setup.md#revocar-el-acceso) para cerrar sesión o eliminar la aplicación.

## Licencia

[MIT](LICENSE)
