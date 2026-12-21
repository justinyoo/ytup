# ytup Upload

## Para qué sirve esta skill

Sube, programa, reanuda o reinicia de forma segura un vídeo de YouTube mediante `ytup upload`. El flujo comprueba el perfil y el canal activos, presenta el plan estructurado de `--dry-run --no-input --json` (pasos, ámbitos OAuth, cuota y visibilidad), exige aprobación explícita del usuario antes de ejecutar con `--yes` y guía la recuperación por reanudación si falla algún paso.

Consulta [SKILL.md](SKILL.md) para ver el flujo completo, los detalles de cuota y los límites de seguridad.

## Instalar con GitHub Copilot CLI

Con GitHub Copilot CLI instalado, ejecuta estos comandos en el terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-upload@ytup
```

Si ya registraste el marketplace `justinyoo/ytup`, omite el primer comando. Si instalaste la colección completa `ytup@ytup`, esta skill ya viene incluida.

Para otros agentes, métodos de instalación y copias locales, consulta [Uso con agentes de IA](../../docs/es-es/guides/ai-agent-skills.md).

## Uso

En una sesión de GitHub Copilot CLI, prueba con:

```text
/ytup-upload Previsualiza y sube talk.mp4 con video.json a mi perfil "work".
```
