# ytup ドキュメント

[English](../README.md) | [한국어](../ko-kr/README.md) | 日本語 | [简体中文](../zh-cn/README.md) | [Español](../es-es/README.md) | [Português (Brasil)](../pt-br/README.md)

`ytup` のドキュメントは Diátaxis フレームワークに沿って構成されています。初期セットアップから始め、タスク別のガイドを参照し、リファレンスで正確なコマンドやスキーマルールを確認し、必要に応じてアーキテクチャとセキュリティ設計を確認できます。

## はじめに

- [クイックスタート](getting-started/quickstart.md) — `--dry-run` でのプレビュー、OAuth クライアントのインストール、サインイン、最初のアップロードまたは更新の実行
- [インストール](getting-started/installation.md) — npm または .NET でのインストール、インストールなしでの実行 (`npx` / `dnx`)、ソースからのビルド
- [Google Cloud のセットアップ](getting-started/google-cloud-setup.md) — デスクトップ アプリ用 OAuth クライアントの作成とインストール、複数アカウントの設定、サインインのトラブルシューティング、アクセス権の取り消し

## ガイド

- [動画のアップロード](guides/uploading.md) — 対話プロンプト、CLI オプション、JSON メタデータ、再開、および `--restart`
- [アップロード済み動画の更新](guides/updating.md) — 変更前後の差分を確認しながらメタデータ、ローカライズ、サムネイル、字幕、再生リスト、公開設定を編集
- [再生リストの管理](guides/playlists.md) — 再生リストの一覧表示、詳細確認、作成、更新、および再生リスト内の動画の追加、削除、並べ替え
- [プロファイルとアップロード既定値](guides/profiles-and-defaults.md) — 複数の Google アカウントと YouTube チャンネルの管理、再利用可能なプロファイル別既定値
- [多言語タイトルと説明文 (ローカライズ)](guides/localizations.md) — 多言語メタデータの作成、マージ、更新、削除
- [スクリプトと自動化](guides/automation.md) — `--no-input`、`--yes`、対象コマンド限定の `--dry-run`、機械可読な `--json` 出力、終了コード
- [AI エージェントでの利用](guides/ai-agent-skills.md) — GitHub Copilot CLI、Claude Code、Codex、Cursor、Gemini CLI への `ytup` Agent Skills のインストールと使い方

## リファレンス

- [コマンドとオプション](reference/commands.md) — 各コマンド (`auth`、`defaults`、`upload`、`update`、`playlist`、`validate`、`schema`) のオプション一覧、共通オプション、環境変数、オプションの並び順、終了コード
- [JSON メタデータとスキーマ](reference/metadata-schema.md) — メタデータファイルの構造、フィールドのマージ優先順位、パス解決、VS Code でのスキーマ補完
- [YouTube API の制限とクォータ](reference/limits-and-quota.md) — 検証ルール、タグや説明文の挙動、字幕の制限、1日あたりのクォータと OAuth スコープ一覧、API の制約

## アーキテクチャとセキュリティ

- [アーキテクチャ概要](architecture/overview.md) — リポジトリ構成 (`.NET`、`npm/`、`skills/`、`website/`)、アップロードおよび更新パイプライン、キャンセル処理、再開状態、`--json`/`--dry-run` の設計、テスト
- [セキュリティ設計](architecture/security.md) — OAuth PKCE と `state` 検証、最小権限、DPAPI/`0600` による保存、シークレットのマスク処理、`InputFileGuard`
- [配布とリリース](architecture/distribution-and-release.md) — サプライチェーン、NuGet RID および npm ネイティブパッケージング、CI/CD、Trusted Publishing、マルチエージェント向けスキル配布
