# AI エージェントでの利用

4 つの [`ytup` AI エージェントスキル](../../../skills/README.ja-jp.md) (`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`) を、標準の skills CLI または各エージェントのネイティブなマーケットプレイス・プラグイン・拡張機能ワークフローからインストールして利用します。スキルの重複インストールを防ぐため、エージェントごとに 1 つのインストール方法を選択してください。

> **注：** 各スキルは `ytup` CLI (`ytup`、`npx -y @ytup/cli`、または `dnx ytup --`) を呼び出します。`npm install --global @ytup/cli` (Node.js 22 以上) または `dotnet tool install --global ytup` (.NET 10 SDK 以上) でグローバルインストールしておくか、スキルからオンデマンド実行できます。

## 利用可能なスキルとワークフロー

4 つのスキルは、YouTube 公開ライフサイクルを安全ゲート付きの専門ステージに分割しています (`ytup-setup` → `ytup-prepare` → `ytup-upload` → `ytup-update`)。

| スキル | ワークフロー | 安全境界 |
| --- | --- | --- |
| [`ytup-setup`](../../../skills/ytup-setup/README.ja-jp.md) | `ytup` の検出・インストール、Google Cloud デスクトップ OAuth のセットアップ案内、プロファイルと `ytup defaults` の管理、認証や権限警告のトラブルシューティングを支援します。 | ブラウザーサインインはユーザーへ委譲し、`~/.ytup` の読み取りや出力は一切行わず、変更操作は `--dry-run --json` で事前プレビューします。 |
| [`ytup-prepare`](../../../skills/ytup-prepare/README.ja-jp.md) | 原稿、メモ、または `.srt`/`.vtt` 字幕から `video.json`、`description*.md`、チャプター、タグ、字幕、多言語 `localizations` を作成・検証します。 | ローカル完結、YouTube API クォータ消費ゼロ。 |
| [`ytup-upload`](../../../skills/ytup-upload/README.ja-jp.md) | 対象プロファイルとチャンネルを確認し、ステップ・スコープ・クォータをプレビューしたうえで、動画のアップロード、予約公開、再開、または再スタートを実行します。 | `--yes` を付けて実行する前に、`upload --dry-run --no-input --json` に対するユーザーの明示的な承認が必要です。 |
| [`ytup-update`](../../../skills/ytup-update/README.ja-jp.md) | アップロード済み動画を確認し、変更前後の差分とクォータコストをプレビューしたうえで、メタデータ、ローカライズ、サムネイル、字幕、再生リスト、公開設定を更新します。 | `--yes` を付けて実行する前に、`update --dry-run --no-input --json` に対するユーザーの明示的な承認が必要です。 |

ディレクトリ構成やローカルでのスキル検証コマンドについては、[`skills/README.ja-jp.md`](../../../skills/README.ja-jp.md)および[リポジトリ概要](../../../README.ja-jp.md#ai-エージェントスキル)を参照してください。

## skills CLI でインストールする

スキルを利用したいプロジェクトのディレクトリで、標準の [skills インストーラー](https://github.com/vercel-labs/skills)を実行します。Node.js と npm が必要で、`npx` がインストーラーをオンデマンドで実行します。

GitHub Copilot の場合:

```sh
npx skills add justinyoo/ytup --skill '*' --agent github-copilot
```

このコマンドは既定で現在のプロジェクトにインストールします。プロジェクト横断のユーザー単位インストールを行う場合は `-g` を付け、特定のスキルのみ導入する場合は `'*'` を `ytup-prepare` などのスキル名に置き換えてください。

他のコーディングエージェントでは、インストーラーの[対応エージェント一覧](https://github.com/vercel-labs/skills/blob/main/README.md#supported-agents)から該当する `--agent` 識別子を指定して同じコマンドを実行します。

### ローカルチェックアウトからインストールする

リモートリポジトリではなくローカルクローンからスキルをインストールする場合は、リポジトリルートで次を実行します。

```sh
npx skills add . --skill '*' --agent github-copilot
```

ローカルインストールでも同じ `--agent` 指定が適用されます。変更は必ず `skills/` 配下で行い、インストーラーが管理するコピー側は編集しないでください。リポジトリをクローンしただけではエージェントにスキルはインストールされません。

## マーケットプレイスやプラグインからインストールする

コレクションのプラグイン/拡張機能識別子は **`ytup`** です。マーケットプレイス識別子も **`ytup`** です。Copilot のマーケットプレイスではさらに、各スキル名 (`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`) による個別プラグインも提供しています。skills CLI でも個別スキルの選択に対応しています。

該当のプラグイン機能を備えた最新バージョンのエージェントを使用し、信頼確認プロンプトの内容を確認してください。組織ポリシーによってカスタムマーケットプレイスやローカルプラグインが制限されている場合があります。このリポジトリ内のマニフェストはリポジトリ独自の配布元を定義するものであり、各ベンダーの公開マーケットプレイスへの掲載を意味するものではありません。

### GitHub Copilot CLI

GitHub からコレクション一式を直接インストールします。

```sh
copilot plugin install justinyoo/ytup
```

または、このリポジトリをマーケットプレイスとして登録・参照してからコレクションをインストールします。

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin marketplace browse ytup
copilot plugin install ytup@ytup
```

代わりに個別のスキルをインストールする場合は、登録済みマーケットプレイスから指定します。

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

`<skill-name>` は一覧にある名前 (`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`) に置き換えてください。各 `skills/<skill-name>/plugin.json` はそのディレクトリの `SKILL.md` を参照します。重複インストールを防ぐため、`ytup@ytup` コレクション一式か個別プラグインのいずれか一方を選択してください。

インストール済みプラグインを確認するには `copilot plugin list` を実行します。これらはターミナルコマンドであり、対話型の Copilot CLI セッション内では同等のコマンドを `/plugin` で始めます。詳しくは [Copilot のプラグインインストールガイド](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/plugins-finding-installing)を参照してください。

### Claude Code CLI

対話型の Claude Code セッション内でマーケットプレイスを追加し、コレクションプラグインをインストールします。

```text
/plugin marketplace add justinyoo/ytup
/plugin install ytup@ytup
```

`/plugin` を開くとインストール済みプラグインとそのスコープを確認できます。インストーラーが表示する再読み込み手順に従うか、新しいセッションを開始してください。プラグインのスキルには名前空間が付きます。例:

```text
/ytup:ytup-prepare talk.mp4 向けに en.srt から video.json と description.md を作成してください。
```

このマーケットプレイスは [`.claude-plugin/marketplace.json`](../../../.claude-plugin/marketplace.json) で定義されています。詳しくは [Claude Code のマーケットプレイスインストールガイド](https://code.claude.com/docs/en/discover-plugins)を参照してください。

### Codex CLI および ChatGPT デスクトップ

ターミナルからリポジトリのマーケットプレイスを登録します。

```sh
codex plugin marketplace add justinyoo/ytup
codex plugin marketplace list
```

対話型の Codex CLI セッションで `/plugins` を実行し、**ytup YouTube Skills** マーケットプレイスを選んで **ytup** をインストールします。同梱スキルを利用するには新しいセッションを開始してください。

ChatGPT デスクトップアプリの Codex でローカルチェックアウトを開く場合は、[`.agents/plugins/marketplace.json`](../../../.agents/plugins/marketplace.json) がリポジトリスコープのマーケットプレイスを提供します。ローカルマーケットプレイスの追加・変更後はアプリを再起動し、**Plugins** から選択してコレクションをインストールしてください。リポジトリ/個人マーケットプレイスの利用可否は利用環境やワークスペースポリシーに依存し、公開プラグインディレクトリとは別扱いです。

OpenAI の[マーケットプレイス設定リファレンス](https://developers.openai.com/plugins/build/plugins#add-a-marketplace-from-the-cli)と[プラグインインストールガイド](https://learn.chatgpt.com/docs/plugins)を参照してください。Codex IDE 拡張機能ではネイティブプラグインが利用できないため、skills インストーラーを使用してください。

### Cursor

Cursor は、このリポジトリのルートにある [Agent Plugin マニフェスト](../../../plugin.json)と [`.cursor-plugin/marketplace.json`](../../../.cursor-plugin/marketplace.json) に対応しています。公式ドキュメントのネイティブマーケットプレイス導入手順では UI を使用します。

1. Teams または Enterprise プランで **Dashboard > Plugins > Team Marketplaces > Add Marketplace** を開き、**Import from Repo** を選択します。
2. `https://github.com/justinyoo/ytup` を入力して **ytup** を確認し、マーケットプレイスのアクセスを設定します (Enterprise では管理者権限が必要な場合があります)。
3. Cursor で **Customize** を開き、チームマーケットプレイスから **ytup** を見つけて **Install** を選択します。

チームマーケットプレイスを使わずにローカルで利用する場合は、リポジトリのプラグインファイルを `<home>/.cursor/plugins/local/ytup/` に配置し、そのディレクトリ直下に `plugin.json` と `skills/` が来る構成にしてください。その後 Cursor を再起動するか **Developer: Reload Window** を実行し、**Customize** で確認します。この方法には組織でローカルプラグインのインポートが許可されている必要があります。ローカルまたはチームプラグインを利用できない場合は、skills CLI も選択肢になります。

詳しくは [Cursor のプラグインおよびマーケットプレイスガイド](https://cursor.com/docs/plugins)を参照してください。

### Gemini CLI

Gemini では [`gemini-extension.json`](../../../gemini-extension.json) を使ってコレクションを拡張機能としてパッケージ化しています。Git が利用可能なターミナルから次を実行します。

```sh
gemini extensions install https://github.com/justinyoo/ytup
```

インストール後に Gemini CLI を再起動し、対話セッション内で `/extensions list` を実行して **ytup** を確認します。`gemini extensions install` のような拡張機能管理コマンドは対話セッション内ではなくターミナルで実行します。詳しくは [Gemini CLI の拡張機能リファレンス](https://geminicli.com/docs/extensions/reference/)を参照してください。

### ローカルチェックアウトからネイティブプラグインを試す

Copilot CLI、Claude Code、Codex では、このリポジトリのルートディレクトリで作業しながら各 **marketplace add** コマンドの `justinyoo/ytup` を `.` に置き換え、同じ手順でインストールできます。Gemini では `gemini extensions install .` を使用します。Cursor のローカルプラグインディレクトリの配置手順は上記のとおりです。

## 機械可読ドキュメント (`/llms.txt`)

`ytup` スキルがインストールされていない AI エージェントや LLM を使う場合は、ドキュメントサイトとあわせて公開されているホスト版 [`llmstxt.org`](https://llmstxt.org/) エンドポイントを直接参照させられます。

- **`https://justinyoo.github.io/ytup/llms.txt`** — ドキュメント構成インデックスとホスト版 JSON Schema の URL
- **`https://justinyoo.github.io/ytup/llms-full.txt`** — `ytup` 全ドキュメントを 1 つの Markdown コンテキストファイルに統合したもの
- **`https://justinyoo.github.io/ytup/llms-small.txt`** — コンテキストウィンドウが小さい環境向けの要約版ドキュメント
- **`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`** — `video.json` の作成・検証用ホスト版 JSON Schema
