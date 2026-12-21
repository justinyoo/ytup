# 설치 방법

npm이나 NuGet으로 `ytup`을 설치하거나, 설치 없이 필요할 때 바로 실행하거나, 소스 코드에서 직접 빌드하여 실행할 수 있습니다.

## 요구 사항

런타임 하나를 선택합니다.

- [**Node.js 22 LTS**](https://nodejs.org/) 이상(npm): Windows, macOS 및 Debian이나 Ubuntu 같은 glibc 기반 Linux(`x64` 및 `arm64`)에서 지원되며 별도의 .NET 런타임이 필요하지 않습니다.
- [**.NET 10 SDK**](https://dotnet.microsoft.com/download) 이상(NuGet): 플랫폼별 패키지(Windows, macOS, glibc 기반 Linux의 `x64` 및 `arm64`)는 자체 포함(Self-contained) 방식이므로 별도의 .NET 11 런타임이 필요하지 않습니다. Alpine Linux(musl)를 포함한 기타 플랫폼은 프레임워크 종속(Framework-dependent) 패키지로 폴백하므로 .NET 11 런타임 이상이 필요합니다.
- **소스 코드에서 빌드**: [.NET 11 SDK](https://dotnet.microsoft.com/download)가 필요합니다.

## npm으로 설치(Node.js 22+)

[`@ytup/cli`](https://www.npmjs.com/package/@ytup/cli)를 전역으로 설치하여 `ytup`을 `PATH`에 추가합니다.

```bash
npm install --global @ytup/cli
ytup --help
```

- 업데이트: `npm update --global @ytup/cli`
- 제거: `npm uninstall --global @ytup/cli`
- npm은 런타임 종속성과 `postinstall` 스크립트 없이 `optionalDependencies`(`@ytup/*`)를 통해 현재 OS와 CPU에 맞는 자체 포함 네이티브 바이너리만 설치합니다.

## .NET으로 설치(.NET 10 SDK+)

[`ytup`](https://www.nuget.org/packages/ytup)을 전역 .NET 도구로 설치합니다.

```bash
dotnet tool install --global ytup
ytup --help
```

- 업데이트: `dotnet tool update --global ytup`
- 제거: `dotnet tool uninstall --global ytup`
- 셸에서 `ytup`을 찾지 못하면 새 터미널을 열고 `~/.dotnet/tools`가 `PATH`에 포함되어 있는지 확인하십시오.

## 설치하지 않고 실행하기

### `npx`로 실행(Node.js 22+)

Windows, macOS 또는 glibc 기반 Linux(`x64`/`arm64`)에서 .NET 런타임 없이 npm을 통해 `ytup`을 바로 실행할 수 있습니다.

```bash
npx -y @ytup/cli auth status
npx -y @ytup/cli --help
```

반드시 범위가 지정된 패키지 `@ytup/cli`(범위 없는 `ytup` 아님)를 사용해야 합니다. `-y` 옵션은 npm의 대화형 설치 확인 프롬프트를 건너뜁니다.

### `dnx`로 실행(.NET 10 SDK+)

`dnx`를 사용하여 nuget.org에서 `ytup`을 바로 실행합니다(Windows, macOS, Linux `x64`/`arm64`에서는 자체 포함 패키지가 자동 선택되며, 기타 플랫폼은 프레임워크 종속 폴백을 사용하므로 .NET 11 런타임 이상이 필요합니다).

```bash
dnx ytup -- auth status
dnx ytup -- --help
```

`dnx`가 `--help`, `--version`, `-v` 같은 옵션을 가로채지 않도록 `ytup` 명령어와 플래그 앞에 `--`를 넣어야 합니다.

## 로컬 클론에서 실행하기

.NET 11 SDK가 설치된 환경에서 리포지토리를 클론한 경우 `--` 뒤에 모든 인수를 `ytup`으로 전달합니다.

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

또는 한 번 빌드한 뒤 실행 파일을 직접 실행할 수도 있습니다.

```bash
# macOS 및 Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows (PowerShell)
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup.exe auth status
```

게시 전에 로컬에서 패키징한 NuGet 또는 npm 패키지를 테스트하려면 [기여 가이드](../../../CONTRIBUTING.md#build-test-and-pack)를 참고하십시오.

## 공유 설정 폴더

npm, .NET 도구, `npx`, `dnx`, 로컬 빌드를 포함한 모든 설치 및 실행 방식은 동일한 `~/.ytup`(Windows에서는 `%USERPROFILE%/.ytup`) 설정 폴더 또는 `YTUP_HOME`에 설정한 절대 경로를 공유합니다. 로그인 상태, 프로필, 업로드 기본값, 저장된 진행 상태는 자동으로 이어집니다. 두 전역 도구가 모두 설치된 경우 `PATH` 순서에 따라 실행되는 `ytup` 바이너리가 결정됩니다.
