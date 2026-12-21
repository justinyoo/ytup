# Distribuição e lançamento

Controles da cadeia de suprimentos, empacotamento NuGet por RID e binários nativos npm, fluxos de CI/CD, Trusted Publishing sem chaves e distribuição multiagente de skills do `ytup`.

## Cadeia de suprimentos

- **Central Package Management e lock files**: todas as versões de pacotes NuGet ficam em [`Directory.Packages.props`](../../../Directory.Packages.props) com arquivos `packages.lock.json` por projeto. O CI restaura com `--locked-mode`.
- **Origem única de pacotes**: [`nuget.config`](../../../nuget.config) restringe a restauração ao `nuget.org` com `packageSourceMapping` explícito.
- **NuGet Audit como erro**: `NuGetAudit` inspeciona pacotes diretos e transitivos (`NuGetAuditMode=all`, `NuGetAuditLevel=low`); com `CI=true`, todos os avisos — incluindo avisos de vulnerabilidade `NU1900`–`NU1904` — falham a compilação.
- **Dependabot (`.github/dependabot.yml`)**:
  - **NuGet**: um pull request semanal agrupado. Como o Dependabot não regenera lock files de projetos que referenciam um projeto atualizado ([dependabot/dependabot-core#13950](https://github.com/dependabot/dependabot-core/issues/13950)), execute `dotnet restore --force-evaluate` no branch do PR e envie os lock files atualizados antes do merge.
  - **SDK do .NET**: abre pull requests somente para novas versões principais, pois `global.json` avança automaticamente (`latestFeature`) entre faixas de recursos e patches.
  - **GitHub Actions**: um pull request semanal agrupado; todas as actions em `.github/workflows/` são fixadas em um SHA de commit completo de 40 caracteres com `permissions` de menor privilégio.
  - **Site da documentação (`/website` npm)**: um pull request semanal agrupado, ignorando `typescript >=7.0.0` até que `@astrojs/check` do Astro ofereça suporte ao TypeScript 7 ([withastro/roadmap#1321](https://github.com/withastro/roadmap/discussions/1321)).
  - **Ferramentas Vally (`/.github/tools/vally`)**: omitido intencionalmente do Dependabot porque o Dependabot do GitHub rejeita pull requests npm que modificam arquivos sob `.github/` com HTTP 400 ([dependabot/dependabot-core#15721](https://github.com/dependabot/dependabot-core/issues/15721)); atualize `.github/tools/vally/package.json` e `package-lock.json` manualmente ao atualizar `@microsoft/vally-cli`.
- **Versionamento derivado de tags**: `MinVer` (`Directory.Build.props`, `MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=0.3`) deriva as versões de assembly e de pacote a partir de tags Git `v*` no momento da compilação/empacotamento (nunca na restauração), mantendo `packages.lock.json` estável entre commits e tags.

## Empacotamento `.NET tool` específico de RID no NuGet

`src/YouTubeUpload.Cli/YouTubeUpload.Cli.csproj` declara `RuntimeIdentifiers` para ferramentas `.NET tool` específicas de RID do .NET 10+, produzindo **oito** artefatos `.nupkg` com `dotnet pack src/YouTubeUpload.Cli -c Release`:

1. Seis executáveis de arquivo único compactados e autocontidos: `win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64` (binários posicionados em `tools/any/<rid>/`).
2. Um pacote alternativo `any` dependente de framework (com `RollForward=Major`), atendendo plataformas como Alpine Linux (musl).
3. Um pacote ponteiro de nível superior `ytup` referenciando os subpacotes.

Como os pacotes RID autocontidos ficam em `tools/any/<rid>/`, usuários no SDK do .NET 10 (LTS) podem instalar e executar o `ytup` (inclusive via `dnx`) sem instalar o runtime do .NET 11.

Trimming e Native AOT permanecem desativados intencionalmente porque `Google.Apis.YouTube.v3` serializa via reflexão de `Newtonsoft.Json` e emite avisos `IL2104`/`IL3053` sob `TreatWarningsAsErrors`.

Ativos dedicados do pacote:

- README do NuGet: [`src/YouTubeUpload.Cli/README.md`](../../../src/YouTubeUpload.Cli/README.md) (URLs absolutas `https://` ou fragmentos validados por `PackageReadmeTests`).
- Ícone do NuGet: PNG 128×128 em `src/YouTubeUpload.Cli/icon.png` renderizado a partir de `assets/icon.svg` (validado por `PackageIconTests`).

## Distribuição npm de binário nativo (`@ytup/cli`)

`npm/scripts/pack.mjs` extrai exatamente os mesmos seis executáveis RID autocontidos dos arquivos `.nupkg` empacotados em **sete** tarballs `.tgz` do npm:

- Seis pacotes de plataforma com escopo: `@ytup/win32-x64`, `@ytup/win32-arm64`, `@ytup/darwin-arm64`, `@ytup/darwin-x64`, `@ytup/linux-x64`, `@ytup/linux-arm64`.
- Um pacote principal: `@ytup/cli` (expondo o binário `ytup` em `bin`, exigindo `engines.node >= 22`, zero dependências de runtime, sem script de `postinstall` e fixando todos os seis pacotes de plataforma na versão exata do lançamento em `optionalDependencies`).

Detalhes de design:

- O pacote principal usa o escopo `@ytup/cli` porque o filtro de typosquatting do servidor npm bloqueia `ytup` sem escopo por considerá-lo muito semelhante a pacotes curtos existentes (`yup`, `tsup`, etc.).
- Os pacotes de plataforma Linux declaram `"libc": ["glibc"]` para que hosts Alpine (musl) ignorem binários incompatíveis e recebam uma dica clara de alternativa apontando para a ferramenta `.NET`.
- O launcher Node.js (`npm/ytup/bin/ytup.js`) inicia o binário da plataforma com `stdio: 'inherit'`, preserva códigos de saída (`0`, `1`, `2`, `3`, `130`), ignora `SIGINT` enquanto aguarda o encerramento via `ConsoleCancellation` do `ytup` e encaminha `SIGTERM`.
- README dedicado do npm: [`npm/ytup/README.md`](../../../npm/ytup/README.md) (verificado por `PackageReadmeTests`).
- `NpmPackageTests` garante paridade de RIDs entre `npm/ytup/lib/platforms.json`, `npm/ytup/package.json` e `YouTubeUpload.Cli.csproj`.

## Fluxos de CI e lançamento

O CI ([`.github/workflows/ci.yml`](../../../.github/workflows/ci.yml)) e os lançamentos ([`.github/workflows/release.yml`](../../../.github/workflows/release.yml)) compartilham o workflow reutilizável [`.github/workflows/_build-and-verify.yml`](../../../.github/workflows/_build-and-verify.yml):

1. **Compilação e testes unitários nos 3 SOs** (`windows-latest`, `macos-latest`, `ubuntu-latest`): restauração NuGet bloqueada, compilação Release, `dotnet test` e `node --test "npm/tests/*.test.mjs"`. Quando `verify-tag: true`, verifica se `GITHUB_REF_NAME` corresponde a `v<MinVer PackageVersion>`.
2. **Empacotamento** (`ubuntu-latest`): empacota todos os 8 arquivos `.nupkg` e extrai/empacota todos os 7 tarballs `.tgz` do npm.
3. **Smoke tests de NuGet nos 3 SOs**: instala os artefatos `.nupkg` empacotados com `DOTNET_ROOT` invalidado (incluindo assinatura Mach-O ad-hoc no Apple Silicon) usando um `packageSourceMapping` estrito para que `ytup*` seja resolvido apenas a partir dos artefatos locais.
4. **Smoke tests de npm nos 3 SOs**: instala `@ytup/cli` no Node.js 22 a partir de um registro de loopback offline isolado (`npm/scripts/smoke-registry.mjs`) com `DOTNET_ROOT` invalidado, verificando instalação de dependência opcional de plataforma única, `--help`, `--version`, diff de `schema`, `validate`, `upload --dry-run`, código de saída `2` e diagnósticos de erro de `--omit=optional`.
5. **Atestado de proveniência de compilação**: `actions/attest-build-provenance` assina todos os artefatos `*.nupkg` e `*.tgz` em pushes para `main` (repositório público) e em cada tag de lançamento.

Alterações no site da documentação rodam no workflow isolado [`.github/workflows/docs.yml`](../../../.github/workflows/docs.yml) (`npm ci`, testes unitários, `astro check`, `astro build`, `verify-build.mjs` e implantação no GitHub Pages em pushes para `main`). `.github/workflows/ci.yml` ignora `website/**` e `.github/workflows/docs.yml`, mantendo a execução de `PackageReadmeTests` em edições em `docs/**`.

### Pipeline de lançamento (tags `v*`)

Enviar uma tag de versão (`vX.Y.Z` ou `vX.Y.Z-*`) dispara `.github/workflows/release.yml`:

1. Executa `_build-and-verify.yml` (`verify-tag: true`) e `attest`.
2. Pausa aguardando aprovação manual no ambiente `release` do GitHub.
3. Executa **`publish-nuget`** e **`publish-npm`** em paralelo usando **Trusted Publishing** sem chaves (`id-token: write`, sem segredos de publicação de longa duração):
   - `publish-nuget` realiza a troca OIDC via `NuGet/login`, envia os subpacotes RID e `any` com `--skip-duplicate` e, depois, envia o pacote ponteiro principal `ytup` de forma estrita.
   - `publish-npm` executa `npm/scripts/publish.mjs` no Node.js 24 (`npm >= 11.5.1`), direcionando pré-lançamentos para `--tag next` e enviando os pacotes de plataforma `@ytup/*` (pulando duplicatas) antes do `@ytup/cli` estrito, com proveniência Sigstore automática do npm.
4. Executa **`github-release`** (`contents: write`), gerando notas de versão estruturadas via `.github/scripts/release-notes.mjs` (comandos de instalação, PRs categorizados por `.github/release.yml`, log de commits first-parent, comandos de verificação de proveniência e checksums SHA-256 dos `.nupkg`) e anexando todos os arquivos `.nupkg`.
5. Para tags estáveis (não pré-lançamento), executa **`sync-skill-versions`**, invocando `.github/scripts/sync-skill-versions.mjs` para alinhar todos os manifestos de plugin/marketplace e os campos `metadata.version` de `skills/*/SKILL.md` com a tag lançada em `main`.

## Skills de agentes de IA e distribuição multiagente

- Quatro Agent Skills autocontidas vivem em [`skills/`](../../../skills/) (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`). Cada diretório reúne `SKILL.md`, `README.md`, `plugin.json`, `references/`, `evals/<name>/eval.yaml`, `thumbnail.svg` e um `thumbnail.png` 1024×1024 estritamente validado derivado de `assets/icon.svg`, para que instalações independentes de plugins por skill funcionem e atendam à política `valid-refs` do Vally.
- Manifestos multiagente compartilham o identificador `ytup` entre GitHub Copilot CLI (`marketplace.json`, `plugin.json` na raiz, `skills/*/plugin.json`), Claude Code (`.claude-plugin/`), Codex CLI e ChatGPT desktop (`.agents/plugins/marketplace.json`, `.codex-plugin/plugin.json`), Cursor (`.cursor-plugin/marketplace.json`) e Gemini CLI (`gemini-extension.json`), documentados em [Uso com agentes de IA](../guides/ai-agent-skills.md).
- [`.github/workflows/skill-lint.yml`](../../../.github/workflows/skill-lint.yml) valida paridade de manifestos, chunks PNG estritos, contratos por skill e sincronização de versões (`tests/skills/*.test.mjs`), executa lint estático de especificação e referências do Vally (`.github/scripts/lint-skills.mjs`) e executa `vally lint --eval-spec <spec> --strict` para cada `eval.yaml` usando ferramentas fixadas de `.github/tools/vally/` instaladas em `$RUNNER_TEMP/skills-validation` com `--ignore-scripts`.
