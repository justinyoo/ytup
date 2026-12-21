# Distribución y publicación

Controles de cadena de suministro, empaquetado NuGet por RID y binario nativo para npm, flujos CI/CD, Trusted Publishing sin claves y distribución de skills para múltiples agentes en `ytup`.

## Cadena de suministro

- **Gestión centralizada de paquetes y archivos de bloqueo**: todas las versiones de paquetes NuGet residen en [`Directory.Packages.props`](../../../Directory.Packages.props) con archivos `packages.lock.json` por proyecto. CI restaura con `--locked-mode`.
- **Fuente única de paquetes**: [`nuget.config`](../../../nuget.config) restringe la restauración a `nuget.org` con un `packageSourceMapping` explícito.
- **NuGet Audit como errores**: `NuGetAudit` inspecciona tanto paquetes directos como transitivos (`NuGetAuditMode=all`, `NuGetAuditLevel=low`); con `CI=true`, todas las advertencias —incluidas las advertencias de vulnerabilidad `NU1900`–`NU1904`— hacen fallar la compilación.
- **Dependabot (`.github/dependabot.yml`)**:
  - **NuGet**: una pull request semanal agrupada. Como Dependabot no regenera los archivos de bloqueo de proyectos que referencian un proyecto actualizado ([dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950)), ejecuta `dotnet restore --force-evaluate` en la rama de la PR y sube los archivos de bloqueo actualizados antes de fusionar.
  - **.NET SDK**: abre pull requests solo para nuevas versiones principales, ya que `global.json` avanza automáticamente (`latestFeature`) entre bandas de características y parches.
  - **GitHub Actions**: una pull request semanal agrupada; cada acción en `.github/workflows/` está fijada a un SHA de confirmación completo de 40 caracteres con `permissions` de mínimo privilegio.
  - **Sitio web de documentación (`/website` npm)**: una pull request semanal agrupada que ignora `typescript >=7.0.0` hasta que `@astrojs/check` de Astro admita TypeScript 7 ([withastro/roadmap#1321](https://github.com/withastro/roadmap/discussions/1321)).
  - **Herramientas de Vally (`/.github/tools/vally`)**: omitidas intencionadamente en Dependabot porque GitHub Dependabot rechaza con HTTP 400 las PR de npm que modifican archivos dentro de `.github/` ([dependabot/dependabot-core#15721](https://github.com/dependabot/dependabot-core/issues/15721)); actualiza manualmente `.github/tools/vally/package.json` y `package-lock.json` al actualizar `@microsoft/vally-cli`.
- **Versionado derivado de etiquetas**: `MinVer` (`Directory.Build.props`, `MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=0.3`) deriva las versiones de ensamblado y paquete a partir de las etiquetas Git `v*` en tiempo de compilación/empaquetado (nunca durante la restauración), lo que mantiene estable `packages.lock.json` entre confirmaciones y etiquetas.

## Empaquetado NuGet `.NET tool` específico por RID

`src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj` declara `RuntimeIdentifiers` de `.NET tool` por RID de .NET 10+ y produce **ocho** artefactos `.nupkg` con `dotnet pack src/YouTubeUpload.Cli -c Release`:

1. Seis ejecutables autocontenidos, comprimidos y en un solo archivo: `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64` (binarios ubicados en `tools/any/<rid>/`).
2. Un paquete alternativo `any` dependiente del framework (con `RollForward=Major`) para plataformas como Alpine Linux (musl).
3. Un paquete puntero `ytup` de nivel superior que referencia los subpaquetes.

Dado que los paquetes RID autocontenidos se ubican bajo `tools/any/<rid>/`, quienes usan el .NET 10 SDK (LTS) pueden instalar y ejecutar `ytup` (incluso mediante `dnx`) sin instalar el runtime de .NET 11.

El recorte (trimming) y Native AOT siguen deshabilitados de forma intencionada porque `Google.Apis.YouTube.v3` serializa mediante reflexión de `Newtonsoft.Json` y emite advertencias `IL2104`/`IL3053` bajo `TreatWarningsAsErrors`.

Recursos dedicados del paquete:

- README de NuGet: [`src/YouTubeUpload.Cli/README.md`](../../../src/YouTubeUpload.Cli/README.md) (URLs absolutas `https://` o fragmentos exigidos por `PackageReadmeTests`).
- Icono de NuGet: PNG de 128×128 en `src/YouTubeUpload.Cli/icon.png` renderizado desde `assets/icon.svg` (verificado por `PackageIconTests`).

## Distribución npm de binarios nativos (`@ytup/cli`)

`npm/scripts/pack.mjs` extrae exactamente los mismos seis ejecutables RID autocontenidos de los archivos `.nupkg` empaquetados para generar **siete** archivos `.tgz` de npm:

- Seis paquetes con ámbito por plataforma: `@ytup/win32-x64`, `@ytup/win32-arm64`, `@ytup/darwin-arm64`, `@ytup/darwin-x64`, `@ytup/linux-x64`, `@ytup/linux-arm64`.
- Un paquete principal: `@ytup/cli` (que expone el ejecutable `ytup` en `bin`, requiere `engines.node >= 22`, tiene cero dependencias en tiempo de ejecución, no incluye script `postinstall` y fija los seis paquetes de plataforma a la versión exacta de lanzamiento en `optionalDependencies`).

Detalles de diseño:

- El paquete principal utiliza el ámbito `@ytup/cli` porque el filtro anti-typosquatting del servidor de npm bloquea `ytup` sin ámbito al considerarlo demasiado similar a paquetes cortos ya existentes (`yup`, `tsup`, etc.).
- Los paquetes de plataforma para Linux declaran `"libc": ["glibc"]` para que los entornos Alpine (musl) omitan binarios incompatibles y reciban una indicación clara que recomienda la herramienta `.NET`.
- El lanzador Node.js (`npm/ytup/bin/ytup.js`) ejecuta el binario de plataforma con `stdio: 'inherit'`, conserva los códigos de salida (`0`, `1`, `2`, `3`, `130`), ignora `SIGINT` mientras espera el apagado ordenado de `ConsoleCancellation` de `ytup` y reenvía `SIGTERM`.
- README dedicado de npm: [`npm/ytup/README.md`](../../../npm/ytup/README.md) (verificado por `PackageReadmeTests`).
- `NpmPackageTests` exige paridad de RID entre `npm/ytup/lib/platforms.json`, `npm/ytup/package.json` y `YouTubeUpload.Cli.csproj`.

## Flujos de CI y publicación

CI ([`.github/workflows/ci.yml`](../../../.github/workflows/ci.yml)) y las publicaciones ([`.github/workflows/release.yml`](../../../.github/workflows/release.yml)) comparten el flujo reutilizable [`.github/workflows/_build-and-verify.yml`](../../../.github/workflows/_build-and-verify.yml):

1. **Compilación y pruebas unitarias en 3 SO** (`windows-latest`, `macos-latest`, `ubuntu-latest`): restauración NuGet bloqueada, compilación Release, `dotnet test` y `node --test "npm/tests/*.test.mjs"`. Cuando `verify-tag: true`, comprueba que `GITHUB_REF_NAME` coincide con `v<MinVer PackageVersion>`.
2. **Empaquetado** (`ubuntu-latest`): empaqueta los 8 archivos `.nupkg` y extrae/empaqueta los 7 archivos `.tgz` de npm.
3. **Pruebas rápidas de NuGet en 3 SO**: instala los artefactos `.nupkg` empaquetados con `DOTNET_ROOT` invalidado (incluida firma ad-hoc Mach-O en Apple Silicon) usando un `packageSourceMapping` estricto para que `ytup*` se resuelva solo desde los artefactos locales.
4. **Pruebas rápidas de npm en 3 SO**: instala `@ytup/cli` en Node.js 22 desde un registro loopback aislado sin conexión (`npm/scripts/smoke-registry.mjs`) con `DOTNET_ROOT` invalidado y comprueba la instalación de la dependencia opcional de una sola plataforma, `--help`, `--version`, el diff de `schema`, `validate`, `upload --dry-run`, el código de salida `2` y el diagnóstico de error de `--omit=optional`.
5. **Certificación de procedencia de compilación**: `actions/attest-build-provenance` firma todos los artefactos `*.nupkg` y `*.tgz` en los envíos a `main` (repositorio público) y en cada etiqueta de publicación.

Los cambios del sitio web de documentación se ejecutan en el flujo aislado [`.github/workflows/docs.yml`](../../../.github/workflows/docs.yml) (`npm ci`, pruebas unitarias, `astro check`, `astro build`, `verify-build.mjs` y despliegue a GitHub Pages en envíos a `main`). `.github/workflows/ci.yml` ignora `website/**` y `.github/workflows/docs.yml`, pero sigue ejecutando `PackageReadmeTests` en ediciones bajo `docs/**`.

### Pipeline de publicación (etiquetas `v*`)

Subir una etiqueta de versión (`vX.Y.Z` o `vX.Y.Z-*`) ejecuta `.github/workflows/release.yml`:

1. Ejecuta `_build-and-verify.yml` (`verify-tag: true`) y `attest`.
2. Hace una pausa a la espera de aprobación manual en el entorno de GitHub `release`.
3. Ejecuta **`publish-nuget`** y **`publish-npm`** en paralelo mediante **Trusted Publishing** sin claves (`id-token: write`, sin secretos de publicación de larga duración):
   - `publish-nuget` intercambia OIDC mediante `NuGet/login`, sube los subpaquetes RID y `any` con `--skip-duplicate` y luego sube el paquete puntero principal `ytup` en modo estricto.
   - `publish-npm` ejecuta `npm/scripts/publish.mjs` en Node.js 24 (`npm >= 11.5.1`), dirige las versiones preliminares a `--tag next` y publica los paquetes de plataforma `@ytup/*` (omitiendo duplicados) antes del paquete estricto `@ytup/cli`, con procedencia Sigstore automática de npm.
4. Ejecuta **`github-release`** (`contents: write`), que genera notas de publicación estructuradas mediante `.github/scripts/release-notes.mjs` (comandos de instalación, PR categorizadas por `.github/release.yml`, historial de confirmaciones del primer padre, comandos de verificación de procedencia y sumas de comprobación SHA-256 de `.nupkg`) y adjunta todos los archivos `.nupkg`.
5. Para etiquetas estables (no preliminares), ejecuta **`sync-skill-versions`**, que invoca `.github/scripts/sync-skill-versions.mjs` para alinear todos los manifiestos de plugin/marketplace y los campos `metadata.version` de `skills/*/SKILL.md` con la etiqueta publicada en `main`.

## Skills de agentes de IA y distribución multiagente

- Cuatro Agent Skills autocontenidas residen en [`skills/`](../../../skills/) (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`). Cada directorio incluye `SKILL.md`, `README.md`, `plugin.json`, `references/`, `evals/<name>/eval.yaml`, `thumbnail.svg` y una `thumbnail.png` de 1024×1024 validada estrictamente y derivada de `assets/icon.svg`, de modo que las instalaciones independientes por skill funcionen y cumplan la política `valid-refs` de Vally.
- Los manifiestos multiagente comparten el identificador `ytup` en GitHub Copilot CLI (`marketplace.json`, `plugin.json` raíz, `skills/*/plugin.json`), Claude Code (`.claude-plugin/`), Codex CLI y ChatGPT desktop (`.agents/plugins/marketplace.json`, `.codex-plugin/plugin.json`), Cursor (`.cursor-plugin/marketplace.json`) y Gemini CLI (`gemini-extension.json`), según se documenta en [Uso con agentes de IA](../guides/ai-agent-skills.md).
- [`.github/workflows/skill-lint.yml`](../../../.github/workflows/skill-lint.yml) valida la paridad de manifiestos, los bloques PNG estrictos, los contratos por skill y la sincronización de versiones (`tests/skills/*.test.mjs`), ejecuta la comprobación estática de especificación y referencias de Vally (`.github/scripts/lint-skills.mjs`) y ejecuta `vally lint --eval-spec <spec> --strict` sobre cada `eval.yaml` utilizando herramientas fijadas en `.github/tools/vally/` instaladas en `$RUNNER_TEMP/skills-validation` con `--ignore-scripts`.
