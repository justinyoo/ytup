# Inicio rápido

Previsualiza un plan de subida en local sin iniciar sesión, conecta tu propio cliente OAuth de Google y sube o edita tu primer vídeo de YouTube desde el terminal.

## 1. Instala `ytup`

Elige npm (Node.js 22+, sin necesidad del entorno de ejecución de .NET) o la herramienta global de .NET (.NET 10 SDK+):

<!-- tabs:install -->
<!-- tab:npm -->
```bash
npm install --global @ytup/cli
```
<!-- tab:.NET -->
```bash
dotnet tool install --global ytup
```
<!-- /tabs -->

Consulta [Instalación](installation.md) para ver otras opciones de instalación, detalles por plataforma y la compilación desde el código fuente.

## 2. Previsualiza una subida sin iniciar sesión

Valida los metadatos y revisa el plan de subida, los permisos necesarios y la estimación de cuota sin crear un proyecto de Google Cloud ni escribir nada en `~/.ytup`.

Desde un clon local del repositorio:

```bash
ytup upload --meta samples/video.json --dry-run
```

O con tu propio archivo de vídeo:

```bash
ytup upload \
  --video my-video.mp4 \
  --title "My video" \
  --dry-run
```

`upload --dry-run` valida todo en local, muestra los pasos previstos, finaliza con el código `0` y nunca se comunica con YouTube ni modifica `~/.ytup`.

## 3. Configura Google Cloud OAuth una sola vez

Crea un cliente OAuth de tipo **Aplicación de escritorio** (Desktop app) en tu proyecto de Google Cloud y descarga su archivo JSON siguiendo [Configuración de Google Cloud](google-cloud-setup.md); después instálalo e inicia sesión:

```bash
ytup auth init
ytup auth login
ytup auth status
```

`ytup auth init` busca el archivo `client_secret*.json` más reciente en la carpeta Descargas, lo instala en `~/.ytup/client_secret.json` con permisos exclusivos para el propietario y elimina el archivo descargado. `ytup auth login` abre el navegador, solicita un nombre de perfil (valor predeterminado: `default`) e inicia sesión.

## 4. Sube tu primer vídeo

Ejecuta `ytup upload` pasando únicamente el archivo de vídeo y responde a las preguntas interactivas:

```bash
ytup upload --video my-video.mp4
```

`ytup` valida los datos de entrada, muestra un resumen con el perfil, la cuenta, el canal de destino, los pasos y la cuota, y pide confirmación. Sube el vídeo como **privado**, adjunta la miniatura, los subtítulos y la lista de reproducción, y solo entonces establece la visibilidad final o la programación. Si algún paso falla, el vídeo permanece privado y volver a ejecutar el mismo comando reanuda el proceso donde se detuvo.

> **Nota:** Ejecutar el ejemplo del repositorio (`samples/video.json`) contra un canal de YouTube no verificado se detiene en el paso de la miniatura personalizada (las miniaturas personalizadas requieren un [canal verificado](https://www.youtube.com/verify)) y deja el vídeo en privado.

Para realizar subidas a partir de un archivo JSON validado mediante esquema en lugar de preguntas interactivas:

```bash
ytup schema --output ytup.schema.json
ytup validate video.json
ytup upload --video my-video.mp4 --meta video.json --dry-run
ytup upload --video my-video.mp4 --meta video.json
```

## 5. Previsualiza una edición en un vídeo ya subido

Una vez subido un vídeo, previsualiza los cambios en metadatos, localizaciones, miniatura, subtítulos, listas de reproducción o visibilidad antes de aplicarlos:

```bash
ytup update \
  --video-id https://youtu.be/<video-id> \
  --title "Updated title" \
  --dry-run
```

A diferencia de `upload --dry-run`, `update --dry-run` inicia sesión con permiso de lectura (`youtube.readonly`) para obtener los valores actuales del vídeo desde YouTube y mostrar un diff antes/después.

## Próximos pasos

- Sigue [Subir vídeos](../guides/uploading.md) y [Actualizar vídeos ya subidos](../guides/updating.md) para consultar los flujos de trabajo completos.
- Configura varios canales y ajustes reutilizables en [Perfiles y valores predeterminados de subida](../guides/profiles-and-defaults.md).
- Automatiza las subidas en scripts o CI con [Scripts y automatización](../guides/automation.md), o conecta agentes de programación mediante [Uso con agentes de IA](../guides/ai-agent-skills.md).
