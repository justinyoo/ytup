# 再生リストの管理

ターミナルから YouTube 再生リストの一覧表示、詳細確認、作成、更新や、再生リスト内の動画の閲覧、追加、削除、並べ替えを実行できます。すべての書き込み操作で変更前後の差分とクォータ見積もりを事前にプレビューし、最小権限の OAuth スコープを使用します。

> [!NOTE]
> `ytup` では再生リストの削除 (`playlists.delete`) を意図的に提供**していません**。`upload` や `update` と同様に、破壊的な削除操作は YouTube Studio でのみ行います (`ytup playlist remove` は再生リストから動画エントリを切り離すだけで、動画本体や再生リスト自体を削除することはありません)。

## 再生リストの一覧表示と詳細確認

サインイン中のチャンネルが所有する再生リストを一覧表示します (`youtube.readonly`、50 件ごとの 1 ページあたり 1 クォータユニット)。

```bash
ytup playlist list
ytup playlist list --privacy public --limit 10
ytup playlist list --json
```

再生リスト ID、`youtube.com/playlist?list=...`、または YouTube Studio の URL を指定して、再生リストのメタデータ、ローカライズ、動画アイテムを確認します (`--limit` の指定には `--items` が必要です)。

```bash
ytup playlist show --playlist-id PL1234567890abcd

ytup playlist show \
  --playlist-id https://www.youtube.com/playlist?list=PL1234567890abcd \
  --items \
  --limit 25
```

各アイテムの行には、**1 始まりの位置** (`#`)、タイトル、動画 ID、公開設定、再生リストのアイテム ID (`Item ID`) が表示されます。重複エントリがある場合は、このアイテム ID を使って `playlist remove --item-id` や `playlist move --item-id` の対象を特定できます。

## 再生リストの作成

タイトル、任意の説明文、公開設定、任意のローカライズをガイド付きプロンプトで入力し、対話形式で再生リストを作成します。

```bash
ytup playlist create
```

オプションを直接指定し、まず `--dry-run` でローカルプレビューを確認することもできます (ネットワーク通信も `~/.ytup` への書き込みも一切行いません)。

```bash
ytup playlist create \
  --title ".NET Deep Dives" \
  --description-file playlist-desc.md \
  --privacy unlisted \
  --language en \
  --localized-title "ko=.NET 딥다이브" \
  --localized-description "ko=.NET 심화 영상 모음입니다." \
  --dry-run
```

`--dry-run` を省略すると対話形式で確認でき、`--yes` に置き換えると確認をスキップできます (`--no-input` または `--json` 指定時は必須です)。再生リストの作成では `playlists.insert` (50 ユニット、`youtube.force-ssl`) を呼び出します。`--privacy` を省略した場合、既定値は `private` になります。

スキーマ検証済みの JSON ファイルに再生リストのメタデータを保存し ([`samples/playlist.json`](../../../samples/playlist.json) および[JSON メタデータとスキーマ](../reference/metadata-schema.md#再生リストメタデータ-json---meta)を参照)、`playlist create` や `playlist update` に `--meta` で渡すこともできます。CLI フラグは JSON の値を上書きします。

```bash
ytup validate --playlist playlist.json

ytup playlist create \
  --meta playlist.json \
  --dry-run

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --meta playlist.json \
  --dry-run
```

## 再生リストのメタデータ更新

`ytup playlist update` は現在の再生リストの状態を読み取り (`playlists.list`、1 ユニット、`youtube.readonly`)、変更前後の差分を表示したうえで、1 回の `playlists.update` 呼び出し (50 ユニット、`youtube.force-ssl`) で変更を適用します。

```bash
# 書き込まずに変更をプレビューする
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --title ".NET Deep Dives (2026)" \
  --privacy public \
  --dry-run

# 対話形式のフィールド選択エディターを開く
ytup playlist update --playlist-id PL1234567890abcd
```

任意フィールドのクリア (`--clear-description`、またはローカライズが 1 件も残っていない場合の `--clear-language`) や、ローカライズのマージ・削除ができます。

```bash
ytup playlist update \
  --playlist-id PL1234567890abcd \
  --clear-description

ytup playlist update \
  --playlist-id PL1234567890abcd \
  --localized-title "ja=.NET ディープダイブ" \
  --remove-localization ko
```

- **未変更のフィールドを自動的に保持**: YouTube の `playlists.update` は、リクエストから省略された `description`、`defaultLanguage`、`localizations` をクリアしてしまいます (`part` から `localizations` を省略した場合も同様です)。そのため、`ytup` は必ず最初に YouTube 上の現在の再生リストを読み取り、未変更のフィールドを再送信することで、タイトルや公開設定の編集によって既存の説明文や翻訳が消去されないようにします。
- **変更なしの検出**: 指定した値がすでに YouTube 上の値と一致している場合、`ytup` は書き込みクォータを消費せずに終了コード `0` で終了します。
- **チャンネル不一致の警告**: 対象再生リストがアクティブプロファイルとは別のチャンネルに属している場合、`ytup` は書き込みを試みる前に警告を表示します (`--json` 出力では `channelMismatch: true` を設定)。

## 再生リスト内の動画の管理

`add` および `move` で指定する `--position` の値は **1 始まり** (`1` = 先頭の動画) で、YouTube Studio で再生リストの**並べ替え (Ordering)** が**手動 (Manual)** に設定されている場合のみ反映されます。

1 本以上の動画を追加します (`playlistItems.insert`、追加する動画 1 本あたり 50 ユニット)。すでに再生リストに含まれている動画は既定でスキップされますが、`--allow-duplicates` を指定すると重複して追加できます。複数の動画に対して `--position` を指定した場合、その位置から順に挿入されます。

```bash
ytup playlist add \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ https://youtu.be/abcDEF123_- \
  --position 1 \
  --dry-run
```

`--video-id` (再生リスト内の該当動画のエントリをすべて削除) または `playlist show --items` で確認した特定の `--item-id` を指定して動画を削除します。

```bash
ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --video-id dQw4w9WgXcQ \
  --dry-run

ytup playlist remove \
  --playlist-id PL1234567890abcd \
  --item-id UEx1234567890 \
  --yes --no-input
```

動画を新しい **1 始まり**の位置に移動します (`playlistItems.update`、50 ユニット。既存のアイテムメモを保持するため `part=snippet` のみを送信します)。

```bash
ytup playlist move \
  --playlist-id PL1234567890abcd \
  --video-id abcDEF123_- \
  --position 1 \
  --dry-run
```

同じ動画が再生リスト内に複数回含まれている場合、`playlist move` は該当する位置とアイテム ID の一覧を表示し、`--item-id <id>` を指定するよう案内します。

## 主な制約

- **1 始まりの位置**: `playlist show --items`、`playlist add --position`、`playlist move --position` はいずれも 1 始まりの位置 (`1` = 先頭の動画) を使用します。`ytup` が内部で YouTube の 0 始まりの `snippet.position` に変換します。
- **位置指定には手動の並べ替え設定が必要**: `add` および `move` で `--position` が反映されるのは、YouTube Studio で再生リストの**並べ替え (Ordering)** が**手動 (Manual)** に設定されている場合のみです。
- **再生リストタイトルの上限**: 1～**150 文字** (動画は 100 文字)。`<`、`>`、および Unicode 行区切り文字 (`U+2028`) は使用できません。
- **再生リストのキーワードタグ**: YouTube Data API v3 では非推奨となりサポートされていないため、`ytup` の `playlist` コマンドでは `--tags` フラグを提供していません。
- **標準のユーザー再生リストのみ更新可能**: YouTube で `playlists.update` が許可されているのは、標準のユーザー再生リスト (`PL` プレフィックス) と旧お気に入り再生リスト (`FL` プレフィックス) のみです。システム再生リストの更新やアイテムの削除では、`playlistOperationUnsupported` エラーが発生します。

`playlist` の全サブコマンドとフラグについては[コマンドとオプション](../reference/commands.md#playlist-コマンド)を、検証ルールとクォータコストについては[YouTube API の制限とクォータ](../reference/limits-and-quota.md)を参照してください。
