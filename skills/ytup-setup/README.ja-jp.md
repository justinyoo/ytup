# ytup Setup

[English](README.md) | [한국어](README.ko-kr.md) | 日本語 | [简体中文](README.zh-cn.md) | [Español](README.es-es.md) | [Português (Brasil)](README.pt-br.md)

## このスキルの用途

`ytup` の検出・インストール、Google Cloud デスクトップ OAuth のセットアップ案内、複数アカウント/チャンネルのプロファイルおよびプロファイル別アップロード既定値 (`ytup defaults`) の管理、`~/.ytup` 内の認証情報を露出させない認証・ファイル権限トラブルシューティングを支援します。

完全なワークフロー、`--json`/`--dry-run` コマンド、安全境界については[SKILL.md](SKILL.md)を参照してください。

## GitHub Copilot CLI でのインストール

GitHub Copilot CLI をインストール済みの状態で、ターミナルから次のコマンドを実行します。

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin install ytup-setup@ytup
```

すでに `justinyoo/ytup` マーケットプレイスを登録済みの場合は 1 行目を省略できます。`ytup@ytup` コレクション一式をインストール済みの場合は、このスキルもすでに含まれています。

他のエージェント、インストール方法、ローカルチェックアウトについては、[AI エージェントでの利用](../../docs/ja-jp/guides/ai-agent-skills.md)を参照してください。

## 使い方

GitHub Copilot CLI セッションで次のように試してみてください。

```text
/ytup-setup ytup のインストールと認証状態を確認し、"work" プロファイルのアップロード既定値を設定してください。
```
