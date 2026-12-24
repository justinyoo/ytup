# Documentación de ytup

[English](../README.md) | [한국어](../ko-kr/README.md) | [日本語](../ja-jp/README.md) | [简体中文](../zh-cn/README.md) | Español | [Português (Brasil)](../pt-br/README.md)

Documentación de `ytup` organizada según el marco Diátaxis: comienza por la configuración inicial, sigue las guías orientadas a tareas, consulta las reglas exactas de comandos y esquema en la referencia o explora la arquitectura y el diseño de seguridad.

## Primeros pasos

- [Inicio rápido](getting-started/quickstart.md) — realiza una vista previa con `--dry-run`, instala tu cliente OAuth, inicia sesión y ejecuta tu primera subida o actualización
- [Instalación](getting-started/installation.md) — instala con npm o .NET, ejecuta sin instalar (`npx` / `dnx`) o compila desde el código fuente
- [Configuración de Google Cloud](getting-started/google-cloud-setup.md) — crea e instala un cliente OAuth de aplicación de escritorio, configura varias cuentas, resuelve problemas de inicio de sesión o revoca el acceso

## Guías

- [Subir vídeos](guides/uploading.md) — preguntas interactivas, opciones de CLI, metadatos JSON, reanudación y `--restart`
- [Actualizar vídeos ya subidos](guides/updating.md) — edita metadatos, localizaciones, miniaturas, subtítulos, listas de reproducción y visibilidad con diffs antes/después
- [Gestionar listas de reproducción](guides/playlists.md) — enumera, inspecciona, crea y actualiza listas de reproducción, y añade, retira o reordena sus vídeos
- [Perfiles y valores predeterminados de subida](guides/profiles-and-defaults.md) — gestiona varias cuentas de Google y canales de YouTube con valores predeterminados reutilizables por perfil
- [Títulos y descripciones localizados](guides/localizations.md) — redacta, combina, actualiza y elimina metadatos multilingües
- [Scripts y automatización](guides/automation.md) — `--no-input`, `--yes`, `--dry-run` acotado, salida `--json` legible por máquina y códigos de salida
- [Uso con agentes de IA](guides/ai-agent-skills.md) — instala y utiliza las Agent Skills de `ytup` en GitHub Copilot CLI, Claude Code, Codex, Cursor y Gemini CLI

## Referencia

- [Comandos y opciones](reference/commands.md) — tablas de opciones por comando (`auth`, `defaults`, `upload`, `update`, `playlist`, `validate`, `schema`), opciones comunes, variables de entorno, orden de opciones y códigos de salida
- [Metadatos JSON y esquema](reference/metadata-schema.md) — estructura del archivo de metadatos, precedencia de combinación de campos, resolución de rutas y autocompletado del esquema en VS Code
- [Límites y cuota de la API de YouTube](reference/limits-and-quota.md) — reglas de validación, particularidades de etiquetas y descripciones, límites de subtítulos, tabla de cuota diaria y ámbitos OAuth, y limitaciones de la API

## Arquitectura y seguridad

- [Descripción general de la arquitectura](architecture/overview.md) — componentes del repositorio (`.NET`, `npm/`, `skills/`, `website/`), flujos de subida y actualización, cancelación, estado de reanudación, diseño de `--json`/`--dry-run` y pruebas
- [Diseño de seguridad](architecture/security.md) — OAuth PKCE y `state`, mínimo privilegio, almacenamiento DPAPI/`0600`, ocultación de secretos e `InputFileGuard`
- [Distribución y publicación](architecture/distribution-and-release.md) — cadena de suministro, empaquetado RID de NuGet y binario nativo de npm, CI/CD, Trusted Publishing y distribución de skills para múltiples agentes
