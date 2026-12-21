# Instalación

Instala `ytup` mediante npm o NuGet, ejecútalo bajo demanda sin instalarlo o compílalo y ejecútalo directamente desde el código fuente.

## Requisitos

Elige un entorno de ejecución (runtime):

- **[Node.js 22 LTS](https://nodejs.org/) o posterior (npm)**: compatible con Windows, macOS y Linux basado en glibc como Debian o Ubuntu (`x64` y `arm64`), sin necesidad de runtime de .NET.
- **[.NET 10 SDK](https://dotnet.microsoft.com/download) o posterior (NuGet)**: los paquetes específicos de plataforma (`x64` y `arm64` en Windows, macOS y Linux basado en glibc) son autocontenidos, por lo que no se necesita un runtime de .NET 11 independiente. Otras plataformas, incluido Alpine Linux (musl), recurren al paquete alternativo dependiente del framework y requieren el runtime de .NET 11 o posterior.
- **Compilar desde el código fuente**: requiere el [.NET 11 SDK](https://dotnet.microsoft.com/download).

## Instalar con npm (Node.js 22+)

Instala [`@ytup/cli`](https://www.npmjs.com/package/@ytup/cli) de forma global para añadir `ytup` a tu `PATH`:

```bash
npm install --global @ytup/cli
ytup --help
```

- Actualizar: `npm update --global @ytup/cli`
- Desinstalar: `npm uninstall --global @ytup/cli`
- npm instala únicamente el binario nativo autocontenido para tu sistema operativo y CPU mediante `optionalDependencies` (`@ytup/*`), sin dependencias en tiempo de ejecución ni script `postinstall`.

## Instalar con .NET (.NET 10 SDK+)

Instala [`ytup`](https://www.nuget.org/packages/ytup) como herramienta global de .NET:

```bash
dotnet tool install --global ytup
ytup --help
```

- Actualizar: `dotnet tool update --global ytup`
- Desinstalar: `dotnet tool uninstall --global ytup`
- Si la shell no encuentra `ytup`, abre un terminal nuevo y comprueba que `~/.dotnet/tools` está en tu `PATH`.

## Ejecutar sin instalar

### Mediante `npx` (Node.js 22+)

Ejecuta `ytup` directamente desde npm en Windows, macOS o Linux basado en glibc (`x64`/`arm64`) sin necesidad del runtime de .NET:

```bash
npx -y @ytup/cli auth status
npx -y @ytup/cli --help
```

Utiliza siempre el paquete con ámbito `@ytup/cli` (no `ytup` sin ámbito); `-y` omite la solicitud interactiva de confirmación de instalación de npm.

### Mediante `dnx` (.NET 10 SDK+)

Ejecuta `ytup` directamente desde nuget.org con `dnx` (los paquetes autocontenidos se seleccionan automáticamente en Windows, macOS y Linux `x64`/`arm64`; otras plataformas usan el paquete alternativo dependiente del framework y necesitan el runtime de .NET 11 o posterior):

```bash
dnx ytup -- auth status
dnx ytup -- --help
```

Coloca `--` antes de los comandos y opciones de `ytup` para que `dnx` no intercepte opciones como `--help`, `--version` o `-v`.

## Ejecutar desde un clon local

Desde un clon del repositorio (con el .NET 11 SDK instalado), pasa todos los argumentos para `ytup` después de `--`:

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

También puedes compilar una sola vez y ejecutar el binario directamente:

```bash
# macOS y Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows (PowerShell)
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup.exe auth status
```

Para probar localmente paquetes NuGet o npm empaquetados antes de publicarlos, consulta [Contribuir](../../../CONTRIBUTING.md#build-test-and-pack).

## Carpeta de configuración compartida

Todos los métodos de instalación y ejecución —incluidos npm, la herramienta de .NET, `npx`, `dnx` y las compilaciones locales— comparten la misma carpeta de configuración `~/.ytup` (`%USERPROFILE%/.ytup` en Windows), o bien la ruta absoluta definida en `YTUP_HOME`. Los inicios de sesión, perfiles, valores predeterminados de subida y el progreso guardado se mantienen automáticamente. Si están instaladas ambas herramientas globales, el orden de `PATH` determina qué ejecutable `ytup` se lanza.
