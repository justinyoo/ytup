# インストール

npm または NuGet から `ytup` をインストールする方法、インストールせずにオンデマンドで実行する方法、およびソースコードから直接ビルド・実行する方法を説明します。

## 要件

いずれか 1 つのランタイムを用意してください。

- **[Node.js 22 LTS](https://nodejs.org/)以降 (npm)**: Windows、macOS、および Debian や Ubuntu などの glibc ベース Linux (`x64` および `arm64`) に対応しています。.NET ランタイムは不要です。
- **[.NET 10 SDK](https://dotnet.microsoft.com/download)以降 (NuGet)**: プラットフォーム別パッケージ (Windows、macOS、glibc ベース Linux の `x64` および `arm64`) は自己完結型のため、別途 .NET 11 ランタイムをインストールする必要はありません。Alpine Linux (musl) を含むその他のプラットフォームではフレームワーク依存パッケージにフォールバックし、.NET 11 ランタイム以降が必要です。
- **ソースからのビルド**: [.NET 11 SDK](https://dotnet.microsoft.com/download)が必要です。

## npm でインストールする (Node.js 22 以上)

[`@ytup/cli`](https://www.npmjs.com/package/@ytup/cli)をグローバルインストールして `ytup` を `PATH` に追加します。

```bash
npm install --global @ytup/cli
ytup --help
```

- 更新: `npm update --global @ytup/cli`
- アンインストール: `npm uninstall --global @ytup/cli`
- npm は `optionalDependencies` (`@ytup/*`) を通じて、使用中の OS と CPU 向けの自己完結型ネイティブバイナリのみをインストールします。ランタイム依存関係はなく、`postinstall` スクリプトも実行しません。

## .NET でインストールする (.NET 10 SDK 以上)

[`ytup`](https://www.nuget.org/packages/ytup)を .NET グローバルツールとしてインストールします。

```bash
dotnet tool install --global ytup
ytup --help
```

- 更新: `dotnet tool update --global ytup`
- アンインストール: `dotnet tool uninstall --global ytup`
- シェルで `ytup` が見つからない場合は、新しいターミナルを開き、`~/.dotnet/tools` が `PATH` に含まれているか確認してください。

## インストールせずに実行する

### `npx` を使う (Node.js 22 以上)

Windows、macOS、または glibc ベース Linux (`x64`/`arm64`) では、.NET ランタイムなしで npm から直接 `ytup` を実行できます。

```bash
npx -y @ytup/cli auth status
npx -y @ytup/cli --help
```

必ずスコープ付きのパッケージ名 `@ytup/cli` を使用してください (スコープなしの `ytup` は使用しません)。`-y` を付けると、npm の対話的なインストール確認プロンプトをスキップできます。

### `dnx` を使う (.NET 10 SDK 以上)

`dnx` を使って nuget.org から直接 `ytup` を実行できます (Windows、macOS、Linux の `x64`/`arm64` では自己完結型パッケージが自動選択されます。その他のプラットフォームではフレームワーク依存パッケージが使用され、.NET 11 ランタイム以降が必要です)。

```bash
dnx ytup -- auth status
dnx ytup -- --help
```

`--help`、`--version`、`-v` などのオプションが `dnx` 側で解釈されないよう、`ytup` のコマンドやフラグの前に `--` を置いてください。

## ローカルクローンから実行する

リポジトリのローカルクローン (.NET 11 SDK インストール済み) から実行する場合は、`--` の後ろに `ytup` への引数を渡します。

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

または、一度ビルドしてから実行ファイルを直接呼び出します。

```bash
# macOS および Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows (PowerShell)
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup.exe auth status
```

公開前にローカルでパッケージ化した NuGet や npm パッケージをテストする方法については、[コントリビューションガイド](../../../CONTRIBUTING.md#build-test-and-pack)を参照してください。

## 共有設定フォルダー

npm、.NET ツール、`npx`、`dnx`、ローカルビルドを含むすべてのインストール・実行方法で、同じ設定フォルダー `~/.ytup` (Windows では `%USERPROFILE%/.ytup`) または `YTUP_HOME` に指定した絶対パスを共有します。サインイン情報、プロファイル、アップロード既定値、保存された進捗は自動的に引き継がれます。両方のグローバルツールをインストールしている場合は、`PATH` の順序によって実行される `ytup` が決まります。
