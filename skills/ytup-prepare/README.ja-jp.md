# ytup Prepare

[English](README.md) | [한국어](README.ko-kr.md) | 日本語 | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## このスキルの用途

原稿、メモ、または `.srt`/`.vtt` 字幕から `video.json`、`description.md`、チャプターのタイムスタンプ、タグ、字幕、多言語 `localizations` を作成し、`ytup validate` と `ytup upload --dry-run --no-input --json` がエラーなしで通るまで、YouTube API クォータ消費ゼロのローカル環境で検証します。

完全なワークフロー、YouTube 検証ルール、安全境界については[SKILL.md](SKILL.md)を参照してください。

## GitHub Copilot CLI でのインストール

GitHub Copilot CLI をインストール済みの状態で、ターミナルから次のコマンドを実行します。

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-prepare@ytup
```

すでに `justinyoo/ytup` マーケットプレイスを登録済みの場合は 1 行目を省略できます。`ytup@ytup` コレクション一式をインストール済みの場合は、このスキルもすでに含まれています。

他のエージェント、インストール方法、ローカルチェックアウトについては、[AI エージェントでの利用](../../docs/ja-jp/guides/ai-agent-skills.md)を参照してください。

## 使い方

GitHub Copilot CLI セッションで次のように試してみてください。

```text
/ytup-prepare keynote.mp4 向けに en.srt から video.json、description.md、韓国語ローカライズを作成し、upload --dry-run がエラー 0 で通るまで検証してください。
```
