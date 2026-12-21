// @ts-check

/**
 * `website/src/content/docs/ja-jp/index.mdx` で使用する日本語 (ja-jp) ランディングページのコピーです。
 * 各ロケールの SHA-256 ベースラインを `.github/localization-state/<locale>.json` で独立して追跡できるよう、
 * 英語版 (`website/src/data/home/root.js`) に対応するロケール別ファイルとして配置しています。
 *
 * インラインのバッククォート表記 (例: `` `--dry-run` ``) は、生の HTML インジェクションや
 * SmartyPants による en ダッシュ変換を起こさずに `HomePage.astro` で安全に `<code>` 要素へ変換されます。
 */
export const homeCopy = {
  ariaIntro: '概要',
  eyebrow: 'YouTube 公開用 CLI',
  heroTitle: 'ターミナルから YouTube 動画をアップロード、更新、公開。',
  heroLead:
    'まず YouTube の制限に対して検証し、自動再開対応の非公開アップロードを実行。サムネイル、字幕、再生リスト、多言語ローカライズも一括管理し、`--dry-run` と `--json` で安全に自動化できます。',
  primaryCta: 'はじめに →',
  secondaryCta: 'コマンドとオプション',
  installNotes: {
    npm: 'Node.js 22 以上 · `@ytup/*` を通じて使用中の OS/CPU 向けの自己完結型ネイティブバイナリのみをインストール。.NET ランタイム不要。',
    dotnet:
      '.NET 10 SDK 以上 · Windows、macOS、Linux (`x64`/`arm64`) 向けの自己完結型 RID パッケージ。',
    npx: 'グローバルインストール不要でオンデマンド実行。必ずスコープ付きの `@ytup/cli` を指定してください (`-y` で npm のインストール確認を省略)。',
    dnx: 'nuget.org から直接実行 (.NET 10 SDK 以上)。`ytup` のコマンドやフラグの前に `--` を置いてください。',
  },
  ariaCapabilities: '主な機能',
  capabilitiesKicker: '主な機能',
  features: [
    {
      num: '01',
      title: '非公開先行と自動再開',
      body: 'すべての動画をまず非公開でアップロードし、サムネイル、字幕、再生リストを適用してから公開または予約公開します。途中で失敗しても再実行でシームレスに再開します。',
    },
    {
      num: '02',
      title: '変更前後の差分付き更新',
      body: '`ytup update` でアップロード済み動画を編集し、`--dry-run` でメタデータ、ローカライズ、字幕、再生リスト、公開予約の差分を事前にプレビューできます。',
    },
    {
      num: '03',
      title: '最小権限 OAuth と PKCE',
      body: 'PKCE (S256)、ループバック `state` 検証、DPAPI/`0600` 保存、任意の `--upload-only` スコープを備えたデスクトップ アプリ用 OAuth クライアントを採用しています。',
    },
    {
      num: '04',
      title: '複数アカウント対応プロファイルと既定値',
      body: '複数の Google アカウントと YouTube チャンネルを名前付きプロファイルに分離し、独立した進捗と再利用可能なプロファイル別 `ytup defaults` で管理できます。',
    },
    {
      num: '05',
      title: '多言語ローカライズ',
      body: 'VS Code の JSON Schema 補完を活用して、多言語のタイトルや `descriptionFile` エントリの作成、マージ、更新、削除を行えます。',
    },
    {
      num: '06',
      title: 'AI エージェントスキルと /llms.txt',
      body: '安全ゲート付きの 4 つの Agent Skills (Copilot CLI、Claude Code、Codex、Cursor、Gemini) に加え、機械可読な `--json` とホスト版 `/llms.txt` を提供します。',
    },
  ],
  ariaSections: 'ドキュメント構成',
  sectionsKicker: 'ドキュメントを探す (Diátaxis)',
  routes: [
    {
      slug: 'getting-started/quickstart',
      label: 'はじめに',
      title: 'クイックスタートと OAuth 設定',
      body: '`--dry-run` でローカルプレビューし、npm または .NET でインストールして、Google Cloud デスクトップ OAuth を一度だけ設定します。',
    },
    {
      slug: 'guides/uploading',
      label: 'ガイド',
      title: 'アップロード、更新、自動化',
      body: 'プロファイル、多言語ローカライズ、CI スクリプト、AI コーディングエージェント向けのタスク別ワークフローです。',
    },
    {
      slug: 'reference/commands',
      label: 'リファレンス',
      title: 'コマンド、スキーマ、クォータ',
      body: '全 CLI フラグ、JSON メタデータのマージ優先順位、YouTube API の検証ルール、1日あたりのクォータコストを確認できます。',
    },
    {
      slug: 'architecture/overview',
      label: 'アーキテクチャ',
      title: 'セキュリティとサプライチェーン',
      body: '再開可能アップロードパイプライン、OAuth PKCE/DPAPI セキュリティモデル、RID/npm パッケージング、Trusted Publishing を解説します。',
    },
  ],
};
