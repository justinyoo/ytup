// @ts-check

/**
 * Textos en español (España) de la página de inicio consumidos por
 * `website/src/content/docs/es-es/index.mdx`.
 *
 * Los fragmentos entre acentos graves (por ejemplo, `` `--dry-run` ``) se convierten de forma segura
 * en elementos `<code>` mediante `HomePage.astro` sin inyección de HTML sin procesar ni alteración
 * tipográfica de guiones.
 */
export const homeCopy = {
  ariaIntro: 'Introducción',
  eyebrow: 'CLI para publicar en YouTube',
  heroTitle: 'Sube, actualiza y publica vídeos de YouTube desde el terminal.',
  heroLead:
    'Valida primero frente a los límites de YouTube, sube en privado con reanudación automática y gestiona miniaturas, subtítulos, listas de reproducción y localizaciones multilingües. Automatiza con seguridad mediante `--dry-run` y `--json`.',
  primaryCta: 'Primeros pasos →',
  secondaryCta: 'Comandos y opciones',
  installNotes: {
    npm: 'Node.js 22+ · Instala solo el binario nativo autocontenido para tu SO y CPU mediante `@ytup/*`. Sin necesidad de runtime de .NET.',
    dotnet:
      '.NET 10 SDK+ · Paquetes RID autocontenidos para Windows, macOS y Linux (`x64`/`arm64`).',
    npx: 'Ejecuta bajo demanda sin instalar de forma global. Usa siempre el paquete con ámbito `@ytup/cli` (`-y` omite la confirmación de npm).',
    dnx: 'Ejecuta directamente desde nuget.org (.NET 10 SDK+). Mantén `--` antes de los comandos y opciones de `ytup`.',
  },
  ariaCapabilities: 'Capacidades principales',
  capabilitiesKicker: 'Capacidades principales',
  features: [
    {
      num: '01',
      title: 'Privado primero y reanudación automática',
      body: 'Sube siempre el vídeo como privado, aplica la miniatura, los subtítulos y la lista de reproducción, y después publica o programa. Si algún paso falla, volver a ejecutar reanuda sin problemas.',
    },
    {
      num: '02',
      title: 'Actualización con diff antes/después',
      body: 'Edita vídeos ya subidos con `ytup update` y previsualiza los diffs de metadatos, localizaciones, subtítulos, listas de reproducción y programación mediante `--dry-run`.',
    },
    {
      num: '03',
      title: 'OAuth de mínimo privilegio y PKCE',
      body: 'Usa un cliente OAuth de aplicación de escritorio con PKCE (S256), validación loopback de `state`, almacenamiento DPAPI/`0600` y el ámbito opcional `--upload-only`.',
    },
    {
      num: '04',
      title: 'Perfiles multicuenta y valores predeterminados',
      body: 'Separa cuentas de Google y canales de YouTube en perfiles con nombre, progreso aislado y `ytup defaults` reutilizables por perfil.',
    },
    {
      num: '05',
      title: 'Localizaciones multilingües',
      body: 'Redacta, combina, actualiza y elimina títulos localizados y entradas `descriptionFile` con autocompletado JSON Schema en VS Code.',
    },
    {
      num: '06',
      title: 'Skills de agentes de IA y /llms.txt',
      body: 'Incluye cuatro Agent Skills con controles de seguridad (Copilot CLI, Claude Code, Codex, Cursor, Gemini), además de salida `--json` legible por máquina y `/llms.txt` alojado.',
    },
  ],
  ariaSections: 'Secciones de documentación',
  sectionsKicker: 'Explora la documentación (Diátaxis)',
  routes: [
    {
      slug: 'getting-started/quickstart',
      label: 'Primeros pasos',
      title: 'Inicio rápido y configuración OAuth',
      body: 'Previsualiza en local con `--dry-run`, instala con npm o .NET y configura Google Cloud Desktop OAuth una sola vez.',
    },
    {
      slug: 'guides/uploading',
      label: 'Guías',
      title: 'Subir, actualizar y automatizar',
      body: 'Flujos de trabajo orientados a tareas para perfiles, localizaciones multilingües, scripts de CI y agentes de IA.',
    },
    {
      slug: 'reference/commands',
      label: 'Referencia',
      title: 'Comandos, esquema y cuota',
      body: 'Todas las opciones de la CLI, precedencia de metadatos JSON, reglas de validación de la API de YouTube y coste de cuota diaria.',
    },
    {
      slug: 'architecture/overview',
      label: 'Arquitectura',
      title: 'Seguridad y cadena de suministro',
      body: 'Flujo de subida reanudable, modelo de seguridad OAuth PKCE/DPAPI, empaquetado RID/npm y Trusted Publishing.',
    },
  ],
};
