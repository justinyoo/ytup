# ytup Prepare

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | Español | [Português (Brasil)](README.pt-br.md)

## Para qué sirve esta skill

Redacta y valida `video.json`, `description.md`, marcas de tiempo de capítulos, etiquetas, subtítulos y `localizations` multilingües a partir de guiones, notas o subtítulos `.srt`/`.vtt` —en local y con cuota cero de la API de YouTube— hasta que `ytup validate` y `ytup upload --dry-run --no-input --json` pasen sin errores.

Consulta [SKILL.md](SKILL.md) para ver el flujo completo, las reglas de validación de YouTube y los límites de seguridad.

## Instalar con GitHub Copilot CLI

Con GitHub Copilot CLI instalado, ejecuta estos comandos en el terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-prepare@ytup
```

Si ya registraste el marketplace `justinyoo/ytup`, omite el primer comando. Si instalaste la colección completa `ytup@ytup`, esta skill ya viene incluida.

Para otros agentes, métodos de instalación y copias locales, consulta [Uso con agentes de IA](../../docs/es-es/guides/ai-agent-skills.md).

## Uso

En una sesión de GitHub Copilot CLI, prueba con:

```text
/ytup-prepare Redacta video.json, description.md y la localización al coreano a partir de en.srt para keynote.mp4, y valida hasta que upload --dry-run pase sin errores.
```
