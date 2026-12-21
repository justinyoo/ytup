# ytup AI エージェントスキル

[English](README.md) | [한국어](README.ko-kr.md) | 日本語 | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

このディレクトリには、`--no-input`、対象コマンド限定の `--dry-run`、機械可読な `--json` 出力を活用しながら、`~/.ytup` 内の認証情報には一切触れずに `ytup` のワークフローを AI コーディングエージェントへ案内する 4 つの専用 Agent Skills が収められています。

## 一般的なワークフロー

```mermaid
flowchart LR
    A["<b>ytup-setup</b><br/>OAuth、プロファイル、既定値"] --> B["<b>ytup-prepare</b><br/>video.json と検証<br/>(ローカル、クォータ 0)"]
    B --> C["<b>ytup-upload</b><br/>ドライラン -> 承認 -> アップロード"]
    C --> D["<b>ytup-update</b><br/>差分確認 -> 承認 -> 編集"]
```

## 利用可能なスキル

| スキル | ワークフロー | 対象コマンド | 安全境界 |
| --- | --- | --- | --- |
| [`ytup-setup`](ytup-setup/README.ja-jp.md) ([`SKILL.md`](ytup-setup/SKILL.md)) | `ytup` (`ytup`、`npx -y @ytup/cli`、`dnx ytup --`) の検出・インストール、Google Cloud デスクトップ OAuth のセットアップ案内、プロファイルと `ytup defaults` の管理、認証や権限警告のトラブルシューティングを支援します。 | `auth *`、`defaults *` | ブラウザーサインインはユーザーへ委譲し、`~/.ytup` の読み取りや出力は一切行わず、変更操作は `--dry-run --json` で事前プレビューします。 |
| [`ytup-prepare`](ytup-prepare/README.ja-jp.md) ([`SKILL.md`](ytup-prepare/SKILL.md)) | 原稿、メモ、または `.srt`/`.vtt` 字幕から `video.json`、`description*.md`、チャプター、タグ、字幕、多言語 `localizations` を作成し、反復的に検証します。 | `validate`、`schema`、`upload --dry-run` | ローカル完結、API クォータ消費ゼロ — 何度でも安全に試行錯誤できます。 |
| [`ytup-upload`](ytup-upload/README.ja-jp.md) ([`SKILL.md`](ytup-upload/SKILL.md)) | 対象の `--profile` とチャンネルを確認し、ステップ・スコープ・クォータをプレビューしたうえで、動画のアップロード、予約公開、再開、または再スタートを実行します。 | `auth status`、`upload` | `--yes` を付けて実行する前に、`upload --dry-run --no-input --json` に対するユーザーの明示的な確認が必要です。 |
| [`ytup-update`](ytup-update/README.ja-jp.md) ([`SKILL.md`](ytup-update/SKILL.md)) | アップロード済み動画を確認し、フィールドごとの変更前後の差分とクォータコストをプレビューしたうえで、メタデータ、`localizations`、サムネイル、字幕、再生リスト、公開設定を更新します。 | `auth status`、`update` | `--yes` を付けて実行する前に、`update --dry-run --no-input --json` に対するユーザーの明示的な確認が必要です。 |

## GitHub Copilot CLI でのインストール

`justinyoo/ytup` をマーケットプレイスとして追加し、コレクションプラグイン一式をインストールします。

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup@ytup
```

個別のスキルプラグインを一覧表示してインストールすることもできます。

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

重複インストールを防ぐため、`ytup@ytup` コレクション一式か個別プラグインのいずれか一方を選択してください。`npx skills`、ローカルチェックアウト、および **Claude Code**、**Codex CLI / ChatGPT デスクトップ**、**Cursor**、**Gemini CLI** でのネイティブインストール方法については、[AI エージェントでの利用](../docs/ja-jp/guides/ai-agent-skills.md)を参照してください。

## ディレクトリ構成

```text
skills/
├── README.md               # この概要ドキュメント
└── <skill-name>/
    ├── SKILL.md            # 正式なエージェント指示書 (YAML フロントマター + ワークフロー)
    ├── README.md           # 人間向けの概要、Copilot CLI インストール手順、使用プロンプト例
    ├── plugin.json         # 個別 Copilot プラグインマニフェスト ("skills": "./")
    ├── references/         # 単独インストールでも機能する自己完結型リファレンス
    ├── evals/<skill-name>/ # Vally 機能評価仕様 (eval.yaml)
    ├── thumbnail.svg       # 編集可能な 1024x1024 サムネイルソース
    └── thumbnail.png       # 厳格に検証された 1024x1024 PNG サムネイル
```

個別プラグインの単独インストールが動作し、かつ Vally の `valid-refs` 仕様チェックを満たすよう、各スキルディレクトリは自己完結型になっています。クロスエージェント向けのコレクションマニフェスト (`plugin.json`、`marketplace.json`、`.claude-plugin/`、`.agents/plugins/`、`.codex-plugin/`、`.cursor-plugin/`、`gemini-extension.json`) はリポジトリルートに配置されています。

## ローカル検証

```sh
# マニフェスト整合性、PNG チャンク準拠、CI ベースライン、リンクポリシーのテスト
node --test "tests/skills/*.test.mjs"

# 任意: 静的な Vally 仕様、リファレンス、評価仕様のリント
npm ci --prefix .github/tools/vally --ignore-scripts
node .github/scripts/lint-skills.mjs skills
for spec in skills/*/evals/*/eval.yaml; do
  .github/tools/vally/node_modules/.bin/vally lint --eval-spec "$spec" --strict
done
```

リポジトリ全体のビルドとテスト手順については、[CONTRIBUTING.md](../CONTRIBUTING.md)および[README.ja-jp.md](../README.ja-jp.md)を参照してください。
