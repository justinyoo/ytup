# Uso con agentes de IA

Instala y utiliza las cuatro [skills de agentes de IA de `ytup`](../../../skills/README.es-es.md) (`ytup-setup`, `ytup-prepare`, `ytup-upload` y `ytup-update`) mediante la CLI estándar de skills o el flujo nativo de marketplace, plugins o extensiones de tu agente. Elige un único método de instalación por agente para evitar instalaciones duplicadas.

> **Nota:** Las skills invocan la CLI de `ytup` (`ytup`, `npx -y @ytup/cli` o `dnx ytup --`). Puedes instalar `ytup` globalmente con `npm install --global @ytup/cli` (Node.js 22+) o `dotnet tool install --global ytup` (.NET 10 SDK+), o dejar que las skills la ejecuten bajo demanda.

## Skills disponibles y flujo de trabajo

Las cuatro skills dividen el ciclo de publicación en YouTube en fases especializadas con controles de seguridad (`ytup-setup` → `ytup-prepare` → `ytup-upload` → `ytup-update`):

| Skill | Flujo de trabajo | Límite de seguridad |
| --- | --- | --- |
| [`ytup-setup`](../../../skills/ytup-setup/README.es-es.md) | Detecta o instala `ytup`, guía la configuración de OAuth de escritorio en Google Cloud, gestiona perfiles y `ytup defaults`, y soluciona advertencias de autenticación o permisos. | Cede el inicio de sesión en el navegador al usuario; nunca lee ni imprime `~/.ytup`; previsualiza modificaciones con `--dry-run --json`. |
| [`ytup-prepare`](../../../skills/ytup-prepare/README.es-es.md) | Redacta y valida `video.json`, `description*.md`, capítulos, etiquetas, subtítulos y `localizations` multilingües a partir de guiones, notas o subtítulos `.srt`/`.vtt`. | Solo en local, cuota cero de la API de YouTube. |
| [`ytup-upload`](../../../skills/ytup-upload/README.es-es.md) | Comprueba el perfil y canal de destino, previsualiza pasos, ámbitos y cuota, y sube, programa, reanuda o reinicia un vídeo. | Exige aprobación explícita del usuario tras `upload --dry-run --no-input --json` antes de ejecutar con `--yes`. |
| [`ytup-update`](../../../skills/ytup-update/README.es-es.md) | Inspecciona un vídeo ya subido, previsualiza el diff antes/después y el coste de cuota, y actualiza metadatos, localizaciones, miniatura, subtítulos, listas de reproducción o visibilidad. | Exige aprobación explícita del usuario tras `update --dry-run --no-input --json` antes de ejecutar con `--yes`. |

Consulta [`skills/README.es-es.md`](../../../skills/README.es-es.md) y la [descripción general del repositorio](../../../README.es-es.md#skills-de-agentes-de-ia) para ver la estructura de directorios y los comandos locales de validación de skills.

## Instalar con la CLI de skills

Desde el proyecto donde quieras usar estas skills, ejecuta el [instalador de skills](https://github.com/vercel-labs/skills) estándar. Se necesitan Node.js y npm; `npx` ejecuta el instalador bajo demanda.

Para GitHub Copilot:

```sh
npx skills add justinyoo/ytup --skill '*' --agent github-copilot
```

Este comando realiza la instalación en el proyecto actual por defecto. Añade `-g` para una instalación a nivel de usuario en todos los proyectos, o sustituye `'*'` por el nombre de una skill concreta como `ytup-prepare`.

Para otros agentes de programación, ejecuta el mismo comando con el identificador `--agent` correspondiente de la [lista de agentes compatibles](https://github.com/vercel-labs/skills/blob/main/README.md#supported-agents) del instalador.

### Usar una copia local

Para instalar las skills desde un clon local en lugar del repositorio remoto, ejecuta desde la raíz del repositorio:

```sh
npx skills add . --skill '*' --agent github-copilot
```

Se aplica la misma selección de `--agent` a las instalaciones locales. Realiza siempre los cambios en `skills/`, no en las copias gestionadas por el instalador. Clonar el repositorio por sí solo no instala las skills para ningún agente.

## Instalar mediante marketplaces y plugins

El identificador de plugin o extensión de la colección es **`ytup`**. Su identificador de marketplace también es **`ytup`**. El marketplace de Copilot ofrece además cada skill como un plugin individual con el nombre de la skill (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`); la CLI de skills también permite seleccionar skills individuales.

Utiliza una versión actual del agente con compatibilidad para plugins y revisa sus avisos de confianza. Las políticas de tu organización pueden restringir los marketplaces personalizados o los plugins locales. Los manifiestos de este repositorio definen sus propias fuentes de distribución; no implican su inclusión en el marketplace público de ningún proveedor.

### GitHub Copilot CLI

Instala la colección completa directamente desde GitHub:

```sh
copilot plugin install justinyoo/ytup
```

También puedes registrar este repositorio como marketplace, explorarlo e instalar la colección:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin marketplace browse ytup
copilot plugin install ytup@ytup
```

Para instalar skills individuales en su lugar, utiliza el marketplace registrado:

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

Sustituye `<skill-name>` por uno de los nombres disponibles: `ytup-setup`, `ytup-prepare`, `ytup-upload` o `ytup-update`. Cada `skills/<skill-name>/plugin.json` apunta al `SKILL.md` de ese directorio. Elige la colección completa `ytup@ytup` o bien plugins individuales para evitar instalaciones duplicadas.

Usa `copilot plugin list` para inspeccionar los plugins instalados. Estos son comandos de terminal; dentro de una sesión interactiva de Copilot CLI, los comandos equivalentes empiezan por `/plugin`. Consulta la [guía de instalación de plugins de Copilot](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/plugins-finding-installing).

### Claude Code CLI

Dentro de una sesión interactiva de Claude Code, añade el marketplace e instala el plugin de la colección:

```text
/plugin marketplace add justinyoo/ytup
/plugin install ytup@ytup
```

Abre `/plugin` para revisar el plugin instalado y su alcance. Sigue cualquier instrucción de recarga que muestre el instalador o inicia una sesión nueva. Las skills instaladas mediante plugin llevan espacio de nombres. Por ejemplo:

```text
/ytup:ytup-prepare Redacta video.json y description.md a partir de en.srt para talk.mp4.
```

El marketplace está definido en [`.claude-plugin/marketplace.json`](../../../.claude-plugin/marketplace.json). Consulta la [guía de instalación de marketplaces de Claude Code](https://code.claude.com/docs/en/discover-plugins).

### Codex CLI y ChatGPT desktop

Registra el marketplace del repositorio desde el terminal:

```sh
codex plugin marketplace add justinyoo/ytup
codex plugin marketplace list
```

En una sesión interactiva de Codex CLI, ejecuta `/plugins`, selecciona el marketplace **ytup YouTube Skills** e instala **ytup**. Inicia una nueva sesión para usar sus skills incluidas.

En una copia local abierta en Codex dentro de la aplicación de escritorio ChatGPT, [`.agents/plugins/marketplace.json`](../../../.agents/plugins/marketplace.json) proporciona el marketplace con alcance de repositorio. Reinicia la aplicación tras añadir o modificar el marketplace local, selecciónalo en **Plugins** e instala la colección. La disponibilidad de marketplaces de repositorio o personales depende de la superficie y de las políticas del espacio de trabajo; es independiente del directorio público de plugins.

Consulta la [referencia de configuración de marketplaces](https://developers.openai.com/plugins/build/plugins#add-a-marketplace-from-the-cli) y la [guía de instalación de plugins](https://learn.chatgpt.com/docs/plugins) de OpenAI. Los plugins nativos no están disponibles en la extensión de Codex para IDE; utiliza el instalador de skills para ese flujo.

### Cursor

Cursor admite el [manifiesto raíz de Agent Plugin](../../../plugin.json) y [`.cursor-plugin/marketplace.json`](../../../.cursor-plugin/marketplace.json) de este repositorio. Su flujo nativo documentado de marketplace se realiza desde la interfaz:

1. En un plan Teams o Enterprise, abre **Dashboard > Plugins > Team Marketplaces > Add Marketplace** y elige **Import from Repo**.
2. Introduce `https://github.com/justinyoo/ytup`, revisa **ytup** y configura el acceso al marketplace. En Enterprise puede requerirse un administrador.
3. En Cursor, abre **Customize**, busca **ytup** en el marketplace del equipo y selecciona **Install**.

Para uso local sin un marketplace de equipo, coloca los archivos de plugin del repositorio en `<home>/.cursor/plugins/local/ytup/`, manteniendo `plugin.json` y `skills/` en la raíz de ese directorio. Reinicia Cursor o ejecuta **Developer: Reload Window** y revisa **Customize**. Esto requiere que tu organización permita importar plugins locales. La CLI de skills es otra alternativa cuando los plugins locales o de equipo no están disponibles.

Consulta la [guía de plugins y marketplaces de Cursor](https://cursor.com/docs/plugins).

### Gemini CLI

Gemini empaqueta la colección como una extensión mediante [`gemini-extension.json`](../../../gemini-extension.json). Desde un terminal con Git disponible:

```sh
gemini extensions install https://github.com/justinyoo/ytup
```

Reinicia Gemini CLI tras la instalación y usa `/extensions list` en la sesión interactiva para inspeccionar **ytup**. Los comandos de gestión de extensiones como `gemini extensions install` se ejecutan en el terminal, no dentro de la sesión interactiva. Consulta la [referencia de extensiones de Gemini CLI](https://geminicli.com/docs/extensions/reference/).

### Probar plugins nativos desde una copia local

Para Copilot CLI, Claude Code y Codex, sustituye `justinyoo/ytup` por `.` en su comando de **añadir marketplace** mientras trabajas en la raíz de este repositorio y luego instala siguiendo el mismo flujo de marketplace. Para Gemini, ejecuta `gemini extensions install .`. El flujo de directorio de plugins locales de Cursor se describe más arriba.

## Documentación legible por máquina (`/llms.txt`)

Cuando trabajas con un agente de IA o un LLM que no tiene instaladas las skills de `ytup`, puedes apuntarlo directamente a los endpoints [`llmstxt.org`](https://llmstxt.org/) alojados junto al sitio web de documentación:

- **`https://justinyoo.github.io/ytup/llms.txt`** — índice estructurado de los conjuntos de documentación y la URL del JSON Schema alojado
- **`https://justinyoo.github.io/ytup/llms-full.txt`** — documentación completa de `ytup` combinada en un único archivo Markdown de contexto
- **`https://justinyoo.github.io/ytup/llms-small.txt`** — documentación resumida para ventanas de contexto más pequeñas
- **`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`** — JSON Schema alojado para redactar y validar `video.json`
