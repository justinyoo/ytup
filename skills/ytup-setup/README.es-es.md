# ytup Setup

[English](README.md) | [한국어](README.ko-kr.md) | [日本語](README.ja-jp.md) | [简体中文](README.zh-cn.md) | Español | [Português (Brasil)](README.pt-br.md)

## Para qué sirve esta skill

Detecta o instala `ytup`, te guía paso a paso por la configuración de OAuth de escritorio en Google Cloud, gestiona perfiles para varias cuentas y canales junto con sus valores predeterminados de subida (`ytup defaults`), y resuelve problemas de autenticación o permisos de archivos sin exponer credenciales de `~/.ytup`.

Consulta [SKILL.md](SKILL.md) para ver el flujo completo, los comandos `--json`/`--dry-run` y los límites de seguridad.

## Instalar con GitHub Copilot CLI

Con GitHub Copilot CLI instalado, ejecuta estos comandos en el terminal:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-setup@ytup
```

Si ya registraste el marketplace `justinyoo/ytup`, omite el primer comando. Si instalaste la colección completa `ytup@ytup`, esta skill ya viene incluida.

Para otros agentes, métodos de instalación y copias locales, consulta [Uso con agentes de IA](../../docs/es-es/guides/ai-agent-skills.md).

## Uso

En una sesión de GitHub Copilot CLI, prueba con:

```text
/ytup-setup Comprueba mi instalación de ytup y el estado de autenticación, y ayúdame a configurar los valores predeterminados de subida para mi perfil "work".
```
