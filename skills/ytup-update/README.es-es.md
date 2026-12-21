# ytup Update

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | Español | [Português (Brasil)](README.pt-br.md)

## Para qué sirve esta skill

Edita los metadatos, las `localizations` (combinar o eliminar), la miniatura personalizada, las pistas de subtítulos (`captions.insert` / `captions.update`), las listas de reproducción o la visibilidad/programación de un vídeo de YouTube ya subido mediante `ytup update`. El flujo previsualiza siempre el diff antes/después y la estimación de cuota con `--dry-run --no-input --json` antes de solicitar confirmación explícita para aplicar los cambios.

Consulta [SKILL.md](SKILL.md) para ver el flujo completo, las restricciones de la API y los límites de seguridad.

## Instalar con GitHub Copilot CLI

Con GitHub Copilot CLI instalado, ejecuta estos comandos en el terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-update@ytup
```

Si ya registraste el marketplace `justinyoo/ytup`, omite el primer comando. Si instalaste la colección completa `ytup@ytup`, esta skill ya viene incluida.

Para otros agentes, métodos de instalación y copias locales, consulta [Uso con agentes de IA](../../docs/es-es/guides/ai-agent-skills.md).

## Uso

En una sesión de GitHub Copilot CLI, prueba con:

```text
/ytup-update Previsualiza la actualización de https://youtu.be/dQw4w9WgXcQ con un título en coreano revisado y el subtítulo ko-fixed.srt, muestra el diff y aplícalo cuando lo confirme.
```
