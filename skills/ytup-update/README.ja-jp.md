# ytup Update

[English](README.md) | [한국어](README.ko-kr.md) | 日本語 | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## このスキルの用途

`ytup update` を使って、アップロード済み YouTube 動画のメタデータ、`localizations` (マージまたは削除)、カスタムサムネイル、字幕トラック (`captions.insert` / `captions.update`)、再生リスト、公開設定/予約公開を編集します。適用前に明示的な確認を求めるにあたって、必ず `--dry-run --no-input --json` で変更前後の差分とクォータ見積もりをプレビューします。

完全なワークフロー、API 制約、安全境界については[SKILL.md](SKILL.md)を参照してください。

## GitHub Copilot CLI でのインストール

GitHub Copilot CLI をインストール済みの状態で、ターミナルから次のコマンドを実行します。

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-update@ytup
```

すでに `justinyoo/ytup` マーケットプレイスを登録済みの場合は 1 行目を省略できます。`ytup@ytup` コレクション一式をインストール済みの場合は、このスキルもすでに含まれています。

他のエージェント、インストール方法、ローカルチェックアウトについては、[AI エージェントでの利用](../../docs/ja-jp/guides/ai-agent-skills.md)を参照してください。

## 使い方

GitHub Copilot CLI セッションで次のように試してみてください。

```text
/ytup-update https://youtu.be/dQw4w9WgXcQ の韓国語タイトル修正と字幕 ko-fixed.srt の更新をプレビューして差分を表示し、確認後に適用してください。
```
