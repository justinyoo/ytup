# Skills de agentes de IA de ytup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | Español | [Português (Brasil)](README.pt-br.md)

Este directorio contiene cuatro Agent Skills especializadas que guían a los agentes de programación de IA a través de los flujos de trabajo de `ytup` mediante `--no-input`, `--dry-run` acotado y salida `--json` legible por máquina, a la vez que mantienen siempre fuera de su alcance las credenciales guardadas en `~/.ytup`.

## Flujo de trabajo habitual

```mermaid
flowchart LR
    A["<b>ytup-setup</b><br/>OAuth, perfiles y valores predeterminados"] --> B["<b>ytup-prepare</b><br/>video.json y validación<br/>(local, cuota 0)"]
    B --> C["<b>ytup-upload</b><br/>simulación -> aprobación -> subida"]
    C --> D["<b>ytup-update</b><br/>diff en vivo -> aprobación -> edición"]
```

## Skills disponibles

| Skill | Flujo de trabajo | Comandos cubiertos | Límite de seguridad |
| --- | --- | --- | --- |
| [`ytup-setup`](ytup-setup/README.es-es.md) ([`SKILL.md`](ytup-setup/SKILL.md)) | Detecta o instala `ytup` (`ytup`, `npx -y @ytup/cli`, `dnx ytup --`), guía la configuración de OAuth de escritorio en Google Cloud, gestiona perfiles y `ytup defaults`, y soluciona advertencias de autenticación o permisos. | `auth *`, `defaults *` | Cede el inicio de sesión en el navegador al usuario; nunca lee ni imprime `~/.ytup`; previsualiza modificaciones con `--dry-run --json`. |
| [`ytup-prepare`](ytup-prepare/README.es-es.md) ([`SKILL.md`](ytup-prepare/SKILL.md)) | Redacta y valida de forma iterativa `video.json`, `description*.md`, capítulos, etiquetas, subtítulos y `localizations` multilingües a partir de guiones, notas o subtítulos `.srt`/`.vtt`. | `validate`, `schema`, `upload --dry-run` | Solo en local, cuota cero de la API — seguro para iterar sin coste. |
| [`ytup-upload`](ytup-upload/README.es-es.md) ([`SKILL.md`](ytup-upload/SKILL.md)) | Comprueba el `--profile` y el canal de destino, previsualiza pasos, ámbitos y cuota, y sube, programa, reanuda o reinicia un vídeo. | `auth status`, `upload` | Exige confirmación explícita del usuario tras `upload --dry-run --no-input --json` antes de ejecutar con `--yes`. |
| [`ytup-update`](ytup-update/README.es-es.md) ([`SKILL.md`](ytup-update/SKILL.md)) | Inspecciona un vídeo ya subido, previsualiza el diff antes/después campo por campo y el coste de cuota, y actualiza metadatos, `localizations`, miniatura, subtítulos, listas de reproducción o visibilidad. | `auth status`, `update` | Exige confirmación explícita del usuario tras `update --dry-run --no-input --json` antes de ejecutar con `--yes`. |

## Instalar con GitHub Copilot CLI

Añade `justinyoo/ytup` como marketplace e instala el plugin completo de la colección:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

También puedes explorar e instalar un plugin de skill individual:

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

Elige la colección completa `ytup@ytup` o bien plugins individuales para evitar instalaciones duplicadas. Para `npx skills`, copias locales e instalación nativa en **Claude Code**, **Codex CLI / ChatGPT desktop**, **Cursor** y **Gemini CLI**, consulta [Uso con agentes de IA](../docs/es-es/guides/ai-agent-skills.md).

## Estructura de directorios

```text
skills/
├── README.md               # Esta descripción general
└── <skill-name>/
    ├── SKILL.md            # Instrucciones autorizadas del agente (frontmatter YAML + flujo)
    ├── README.md           # Descripción para humanos, instalación en Copilot CLI y ejemplo de uso
    ├── plugin.json         # Manifiesto de plugin individual de Copilot ("skills": "./")
    ├── references/         # Documentos de referencia autocontenidos para instalación independiente
    ├── evals/<skill-name>/ # Especificación de evaluación de capacidad Vally (eval.yaml)
    ├── thumbnail.svg       # Archivo fuente editable de la miniatura 1024x1024
    └── thumbnail.png       # Miniatura PNG 1024x1024 validada estrictamente
```

Cada directorio de skill es autocontenido para que las instalaciones individuales de plugin funcionen de forma independiente y cumplan la comprobación de especificación `valid-refs` de Vally. Los manifiestos de colección multiagente (`plugin.json`, `marketplace.json`, `.claude-plugin/`, `.agents/plugins/`, `.codex-plugin/`, `.cursor-plugin/` y `gemini-extension.json`) residen en la raíz del repositorio.

## Validación local

```sh
# Paridad de manifiestos, cumplimiento de bloques PNG, línea base de CI y pruebas de política de enlaces
node --test "tests/skills/*.test.mjs"

# Comprobación estática opcional de especificación, referencias y eval-spec de Vally
npm ci --prefix .github/tools/vally --ignore-scripts
node .github/scripts/lint-skills.mjs skills
for spec in skills/*/evals/*/eval.yaml; do
  .github/tools/vally/node_modules/.bin/vally lint --eval-spec "$spec" --strict
done
```

Consulta [CONTRIBUTING.md](../CONTRIBUTING.md) y [README.es-es.md](../README.es-es.md) para ver las instrucciones completas de compilación y pruebas del repositorio.
