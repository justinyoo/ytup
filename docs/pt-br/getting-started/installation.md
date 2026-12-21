# Instalação

Instale o `ytup` pelo npm ou NuGet, execute sob demanda sem instalar ou compile e execute diretamente a partir do código-fonte.

## Requisitos

Escolha um runtime:

- **[Node.js 22 LTS](https://nodejs.org/) ou superior (npm)**: compatível com Windows, macOS e Linux baseado em glibc, como Debian ou Ubuntu (`x64` e `arm64`), sem necessidade do runtime do .NET.
- **[SDK do .NET 10](https://dotnet.microsoft.com/download) ou superior (NuGet)**: os pacotes específicos de plataforma (`x64` e `arm64` no Windows, macOS e Linux baseado em glibc) são autocontidos, portanto não exigem um runtime do .NET 11 separado. Outras plataformas, incluindo Alpine Linux (musl), usam o pacote alternativo dependente de framework e exigem o runtime do .NET 11 ou superior.
- **Compilar a partir do código-fonte**: requer o [SDK do .NET 11](https://dotnet.microsoft.com/download).

## Instalar com npm (Node.js 22+)

Instale [`@ytup/cli`](https://www.npmjs.com/package/@ytup/cli) globalmente para adicionar `ytup` ao seu `PATH`:

```bash
npm install --global @ytup/cli
ytup --help
```

- Atualizar: `npm update --global @ytup/cli`
- Desinstalar: `npm uninstall --global @ytup/cli`
- O npm instala apenas o binário nativo autocontido correspondente ao seu sistema operacional e CPU por meio de `optionalDependencies` (`@ytup/*`), sem dependências de runtime e sem script de `postinstall`.

## Instalar com .NET (SDK do .NET 10+)

Instale [`ytup`](https://www.nuget.org/packages/ytup) como ferramenta global do .NET:

```bash
dotnet tool install --global ytup
ytup --help
```

- Atualizar: `dotnet tool update --global ytup`
- Desinstalar: `dotnet tool uninstall --global ytup`
- Se o shell não encontrar `ytup`, abra um novo terminal e verifique se `~/.dotnet/tools` está no seu `PATH`.

## Executar sem instalar

### Usando `npx` (Node.js 22+)

Execute o `ytup` diretamente a partir do npm no Windows, macOS ou Linux baseado em glibc (`x64`/`arm64`) sem precisar do runtime do .NET:

```bash
npx -y @ytup/cli auth status
npx -y @ytup/cli --help
```

Use sempre o pacote com escopo `@ytup/cli` (não `ytup` sem escopo); `-y` ignora o prompt interativo de confirmação de instalação do npm.

### Usando `dnx` (SDK do .NET 10+)

Execute o `ytup` diretamente a partir do nuget.org com `dnx` (os pacotes autocontidos são selecionados automaticamente no Windows, macOS e Linux `x64`/`arm64`; outras plataformas usam o pacote alternativo dependente de framework e exigem o runtime do .NET 11 ou superior):

```bash
dnx ytup -- auth status
dnx ytup -- --help
```

Coloque `--` antes dos comandos e flags do `ytup` para que o `dnx` não intercepte opções como `--help`, `--version` ou `-v`.

## Executar a partir de um clone local

A partir de um clone do repositório (com o SDK do .NET 11 instalado), passe tudo após `--` para o `ytup`:

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

Ou compile uma vez e execute o binário diretamente:

```bash
# macOS e Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows (PowerShell)
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup.exe auth status
```

Para testar pacotes NuGet ou npm empacotados localmente antes da publicação, consulte [Como contribuir](../../../CONTRIBUTING.md#build-test-and-pack).

## Pasta de configurações compartilhada

Todos os métodos de instalação e execução — incluindo npm, ferramenta do .NET, `npx`, `dnx` e compilações locais — compartilham a mesma pasta de configurações `~/.ytup` (`%USERPROFILE%/.ytup` no Windows), ou o caminho absoluto definido em `YTUP_HOME`. Logins, perfis, padrões de envio e progresso salvo são mantidos automaticamente. Se ambas as ferramentas globais estiverem instaladas, a ordem do `PATH` determina qual executável `ytup` será executado.
