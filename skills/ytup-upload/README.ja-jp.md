# ytup Upload

[English](README.md) | [한국어](README.ko-kr.md) | 日本語 | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## このスキルの用途

`ytup upload` を使って YouTube 動画を安全にアップロード、予約公開、再開、または再スタートします。アクティブプロファイルとチャンネルを確認し、構造化された `--dry-run --no-input --json` 計画 (ステップ、OAuth スコープ、クォータ、公開設定) を提示したうえで、`--yes` 付きで実行する前にユーザーの明示的な承認を求め、ステップ失敗時には再開手順を案内します。

完全なワークフロー、クォータ詳細、安全境界については[SKILL.md](SKILL.md)を参照してください。

## GitHub Copilot CLI でのインストール

GitHub Copilot CLI をインストール済みの状態で、ターミナルから次のコマンドを実行します。

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-upload@ytup
```

すでに `justinyoo/ytup` マーケットプレイスを登録済みの場合は 1 行目を省略できます。`ytup@ytup` コレクション一式をインストール済みの場合は、このスキルもすでに含まれています。

他のエージェント、インストール方法、ローカルチェックアウトについては、[AI エージェントでの利用](../../docs/ja-jp/guides/ai-agent-skills.md)を参照してください。

## 使い方

GitHub Copilot CLI セッションで次のように試してみてください。

```text
/ytup-upload "work" プロファイル向けに video.json を使って talk.mp4 をプレビューしてアップロードしてください。
```
