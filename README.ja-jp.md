# <img src="assets/icon.svg" alt="" width="32" height="32" align="absmiddle" /> ytup

[English](README.md) | [한국어](README.ko-kr.md) | 日本語 | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

[![npm バージョン](https://img.shields.io/npm/v/%40ytup%2Fcli?logo=npm&label=npm)](https://www.npmjs.com/package/@ytup/cli)
[![npm ダウンロード数](https://img.shields.io/npm/d18m/%40ytup%2Fcli?logo=npm&label=npm%20downloads)](https://www.npmjs.com/package/@ytup/cli)
[![NuGet バージョン](https://img.shields.io/nuget/v/ytup?logo=nuget&label=NuGet)](https://www.nuget.org/packages/ytup)
[![NuGet ダウンロード数](https://img.shields.io/nuget/dt/ytup?logo=nuget&label=NuGet%20downloads)](https://www.nuget.org/packages/ytup)
[![GitHub スター](https://img.shields.io/github/stars/justinyoo/ytup?style=flat&logo=github&label=GitHub%20stars)](https://github.com/justinyoo/ytup)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-ea4aaa?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/justinyoo)

`ytup` は、YouTube Studio で画面を操作することなく、ターミナルから YouTube 動画のアップロード、更新、公開を行える .NET 11 コマンドラインツールです。次の 3 つの方法で操作できます。

- **対話モード**: `ytup upload` または `ytup update` を実行し、プロンプトに沿って入力します。説明文はエディターで開きます。
- **オプション指定**: タイトル、タグ、ローカライズ (多言語メタデータ)、サムネイル、字幕、再生リスト、公開設定または公開予約をコマンドラインで渡します。
- **JSON メタデータ**: JSON ファイルでメタデータを管理でき、VS Code ではスキーマに基づく補完と検証を利用できます。

アップロード時には、まず YouTube の制限に対してローカルで検証を行い、動画を**非公開 (private)** でアップロードしてからサムネイル、字幕、再生リストを設定し、最後に公開・限定公開・予約公開へ切り替えます。途中で失敗した場合も動画は非公開のまま保たれ、同じコマンドを再実行すると中断箇所から再開できます (ファイル送信の中断からの再開にも対応)。また、`ytup update` でアップロード済み動画を編集できるほか、名前付きの**プロファイル** (`auth login --profile`、`auth switch --profile`、`auth list`) やプロファイルごとのアップロード既定値 (`ytup defaults`) を使って、複数の Google アカウントや YouTube チャンネルを管理できます。

## ドキュメント クイックリンク

- [ドキュメントサイト](https://justinyoo.github.io/ytup/ja-jp/) — 検索対応の Astro Starlight サイト。連動インストールタブ、[ホスト版 JSON Schema](https://justinyoo.github.io/ytup/schemas/ytup.schema.json)、[`/llms.txt`](https://justinyoo.github.io/ytup/llms.txt) を提供
- [ドキュメント ハブ](docs/ja-jp/README.md) — GitHub 上の Diátaxis インデックス (はじめに、ガイド、リファレンス、アーキテクチャ)
- [Google Cloud のセットアップ](docs/ja-jp/getting-started/google-cloud-setup.md) — OAuth クライアントの作成とインストール、サインインのトラブルシューティング、アクセス権の取り消し
- [コマンドとオプション](docs/ja-jp/reference/commands.md) — 各コマンド (`auth`、`defaults`、`upload`、`update`、`validate`、`schema`) のオプション一覧、共通オプション、環境変数、終了コード
- [スクリプトと自動化](docs/ja-jp/guides/automation.md) — `--no-input`、`--yes`、対象コマンド限定の `--dry-run`、機械可読な `--json` の使用例
- [AI エージェントでの利用](docs/ja-jp/guides/ai-agent-skills.md) — GitHub Copilot CLI、Claude Code、Codex、Cursor、Gemini CLI への `ytup` AI エージェントスキルのインストールと使い方
- [アーキテクチャとセキュリティ](docs/ja-jp/architecture/overview.md) — リポジトリ構成、アップロード・更新フロー、[セキュリティ設計](docs/ja-jp/architecture/security.md)、[リリース パイプライン](docs/ja-jp/architecture/distribution-and-release.md)
- [コントリビューションガイド](CONTRIBUTING.md) — ビルド、テスト、パッケージング、ロックファイル、スキルのリント、スキーマ再生成

## 要件

- **ランタイム (いずれか 1 つ)**:
  - [Node.js 22 LTS](https://nodejs.org/)以降 (npm 利用時): Windows、macOS、および Debian や Ubuntu などの glibc ベース Linux (`x64`/`arm64`) で動作します。
  - [.NET 10 SDK](https://dotnet.microsoft.com/download)以降 (NuGet 利用時): プラットフォーム別パッケージ (Windows、macOS、glibc ベース Linux の `x64`/`arm64`) は自己完結型のため、別途 .NET 11 ランタイムをインストールする必要はありません。Alpine Linux (musl) を含むその他のプラットフォームではフレームワーク依存パッケージが使用され、.NET 11 ランタイム以降が必要です。
- ソースからのビルドには .NET 11 SDK が必要です。
- YouTube チャンネルを持つ Google アカウントと、管理可能な Google Cloud プロジェクト ([Google Cloud のセットアップ](docs/ja-jp/getting-started/google-cloud-setup.md)を参照)。

## インストール

### npm を使う (Node.js 22 以上)

[npmjs.com](https://www.npmjs.com/package/@ytup/cli)から `@ytup/cli` をグローバルインストールすると、`ytup` コマンドを使えるようになります。

```bash
npm install --global @ytup/cli
ytup --help
```

- 更新するには `npm update --global @ytup/cli`、アンインストールするには `npm uninstall --global @ytup/cli` を実行します。
- インストールせずに実行するには `npx -y @ytup/cli --help` を使用します ([インストールせずに実行する](docs/ja-jp/getting-started/installation.md#インストールせずに実行する)を参照)。
- npm は `optionalDependencies` (`@ytup/*`) を通じて、使用中の OS と CPU 向けの自己完結型ネイティブバイナリのみをインストールします (`postinstall` スクリプトは実行しません)。

### .NET を使う (.NET 10 SDK 以上)

[nuget.org](https://www.nuget.org/packages/ytup)から `ytup` を .NET グローバルツールとしてインストールします。

```bash
dotnet tool install --global ytup
ytup --help
```

- 更新するには `dotnet tool update --global ytup`、アンインストールするには `dotnet tool uninstall --global ytup` を実行します。
- インストールせずに実行するには (.NET 10 SDK 以降)、`dnx ytup -- --help` を使用します ([インストールせずに実行する](docs/ja-jp/getting-started/installation.md#インストールせずに実行する)を参照)。
- シェルで `ytup` が見つからない場合は、新しいターミナルを開き、`~/.dotnet/tools` が `PATH` に含まれているか確認してください。
- nuget.org ではなくローカルクローンからビルドしたパッケージをテストするには、パッケージ化してから `dnx ytup --source ./artifacts/packages --prerelease -- --help` で実行します (ローカルでの `dotnet tool` および npm スモークテストの手順は[コントリビューションガイド](CONTRIBUTING.md)を参照)。

どちらのインストール方法も同じ設定フォルダー (`~/.ytup`) を共有するため、サインイン状態、プロファイル、アップロード既定値、保存された進捗は自動的に引き継がれます。両方をインストールしている場合、どの `ytup` が実行されるかは `PATH` の優先順位で決まります。

## クイックスタート

```bash
# まずはサンプルを試します (Google の設定やサインインは不要です)
ytup upload --meta samples/video.json --dry-run

# 初回のみ: デスクトップ アプリ用の OAuth クライアントを作成し (docs/ja-jp/getting-started/google-cloud-setup.md を参照)、次を実行します
ytup auth init
ytup auth login

# 自身の動画をアップロードします (残りの項目は ytup が対話形式で確認します)
ytup upload --video my-video.mp4

# アップロード済み動画のメタデータ、ローカライズ、サムネイル、字幕、再生リスト、公開設定を編集します
ytup update --video-id https://youtu.be/<video-id> --title "Updated title" --dry-run
```

- `upload --dry-run` はクライアントシークレットもサインインも必要ありません。空の `YTUP_HOME` でも実行計画を表示して終了コード `0` で終了し、設定フォルダーには何も書き込みません。一方、`update --dry-run` は差分を表示する前に動画の現在値を取得するためサインインします。変更を伴う `auth` (`init`、`logout`、`remove`) および `defaults` (`set`、`clear`) コマンドも `--dry-run` に対応しており、エージェントやスクリプトのワークフローでは `--json` を指定して機械可読な出力を得られます ([スクリプトと自動化](docs/ja-jp/guides/automation.md)を参照)。
- `ytup upload --video my-video.mp4` は、サンプルではなく手元の動画を対話形式でアップロードする手順です。サンプルではカスタムサムネイルを指定しているため[確認済みチャンネル](https://www.youtube.com/verify)が必要です。未確認のチャンネルで実行するとサムネイル設定ステップで停止し、動画は非公開のまま残ります。

## AI エージェントスキル

`ytup` には [`skills/`](skills/) 配下に 4 つの専用 AI エージェントスキルが同梱されており、`--no-input`、`--dry-run`、`--json` を活用して OAuth とプロファイルのセットアップ、ローカルでのメタデータ作成、ドライランで確認済みの安全なアップロード、公開済み動画の更新をコーディングエージェントにガイドします。

| スキル | 概要 |
| --- | --- |
| [`ytup-setup`](skills/ytup-setup/README.ja-jp.md) | `ytup` の検出・インストール、Google Cloud デスクトップ OAuth のセットアップ案内、プロファイルとプロファイル別アップロード既定値の管理、認証トラブルシューティングを支援します。 |
| [`ytup-prepare`](skills/ytup-prepare/README.ja-jp.md) | API クォータを消費せずに、`video.json`、`description*.md`、チャプター、タグ、字幕、多言語 `localizations` をローカルで作成・検証します。 |
| [`ytup-upload`](skills/ytup-upload/README.ja-jp.md) | 対象プロファイルとチャンネルを確認し、`upload --dry-run --json` で計画をプレビューしたうえで、明示的な承認を得て動画のアップロード・予約公開・再開を実行します。 |
| [`ytup-update`](skills/ytup-update/README.ja-jp.md) | `update --dry-run --json` で変更前後の差分とクォータをプレビューし、明示的な承認を得てアップロード済み YouTube 動画を編集します。 |

### GitHub Copilot CLI でのインストール

このリポジトリをマーケットプレイスとして追加し、`ytup` コレクションプラグイン一式をインストールします。

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

個別のスキルプラグイン (`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`) を一覧表示してインストールすることもできます。

```sh
copilot plugin marketplace browse ytup
copilot plugin install ytup-prepare@ytup
```

重複インストールを防ぐため、コレクション一式 (`ytup@ytup`) か個別プラグインのいずれか一方を選択してください。`npx skills`、ローカルチェックアウト、および **Claude Code**、**Codex CLI / ChatGPT デスクトップ**、**Cursor**、**Gemini CLI** でのネイティブインストール方法については、[AI エージェントでの利用](docs/ja-jp/guides/ai-agent-skills.md)を参照してください。

## セキュリティ

- **OAuth と最小権限**: PKCE (S256)、`state` 検証付きの `127.0.0.1` ループバックリダイレクト、5 分タイムアウトを備えたデスクトップ アプリ用クライアントを使用します。既定では `auth login` が `youtube.force-ssl`、`openid`、`email` を要求するため、1 回のサインインでアップロード、チャンネル表示、字幕、再生リスト、公開処理まで完結します。非公開アップロードとサムネイル設定のみに権限を絞りたい場合は、`--upload-only` を指定して `youtube.upload`、`youtube.readonly`、`openid`、`email` のみを要求できます。`ytup` が `youtube` や `youtubepartner` を要求することはありません。
- **トークンとファイルの保護**: トークン、アップロード進捗、プロファイル設定、`client_secret.json` はすべて `~/.ytup` に保存されます (Windows では DPAPI、それ以外の OS では `0700` フォルダー内に `0600` で保存)。`--verbose` を付けてもシークレットが出力されることはなく、入力ファイルは種別ごとの許可リストと設定フォルダー除外ルールで検証されます。
- 詳しくは[セキュリティ設計](docs/ja-jp/architecture/security.md)を、サインアウトやアプリの削除手順は[アクセス権の取り消し](docs/ja-jp/getting-started/google-cloud-setup.md#アクセス権の取り消し)を参照してください。

## ライセンス

[MIT](LICENSE)
