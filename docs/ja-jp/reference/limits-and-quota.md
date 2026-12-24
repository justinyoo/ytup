# YouTube API の制限とクォータ

`ytup` が適用するローカル検証ルール、YouTube Data API v3 のクォータと OAuth スコープのコスト、プラットフォーム特有の挙動、および未対応機能のリファレンスです。

## ローカル検証ルール

`ytup validate` (`--playlist` を含む)、`ytup upload`、`ytup upload --dry-run`、`ytup playlist` は API クォータを消費する前に以下のチェックを実行します (`ytup update` および `ytup playlist update` も編集対象フィールドに同じ制約を適用します)。

| フィールド | 必須ルール (エラー) | 警告と備考 |
| --- | --- | --- |
| `video` | `upload` では必須。ファイルが存在し、許可された動画拡張子で、最大 **256 GB**。 | `validate` では省略時に警告 (`--video` で後から指定可能なため)。 |
| `title` | `upload` では必須。**1～100 文字**、`<` と `>` は不可。 | |
| `description` / `descriptionFile` | 最大 **5,000 文字** (Unicode コードポイント)、`<` と `>` は不可。`.txt` または `.md` ファイルは最大 **64 KB**。同一ソース内での併用不可。 | **5,000 UTF-8 バイト**超 (日本語・韓国語・中国語で約 1,666 文字) で警告。[説明文の制限に関する補足](#youtube-api-特有の挙動)を参照。 |
| `tags` | YouTube の計算式による合計長が最大 **500 文字** (タグ間のカンマが各 +1、スペースを含むタグは引用符として +2 で計算)。タグ内に `<`、`>`、`,` は不可。 | YouTube が受け入れるものの**黙って破棄するタグ**に対して警告: **100 文字**超、ASCII または Latin-1 の 1 文字タグ (`a` など)、重複タグ (大文字・小文字違いの重複も破棄される場合あり)。 |
| `thumbnail` | 有効な JPEG または PNG のファイル署名を持つ `.jpg`、`.jpeg`、`.png`。最大 **50 MB**、カテゴリが Movies (`30`) の場合は **2 MB**。 | [確認済み YouTube チャンネル](https://www.youtube.com/verify)が必要。 |
| `captions` | 有効な BCP-47 `lang`。拡張子は `.srt`、`.vtt`、`.sbv`、`.sub`、`.ttml`、`.dfxp`、`.scc`、`.smi`、`.sami`、`.stl`、`.cap` のいずれか。最大 **100 MiB** (`captions.insert`) または **20 MiB** (`captions.update`)。`(lang, name)` ペアが一意。任意の `name` は最大 **150 文字**。 | `captions.update` では自動生成 (ASR) トラックを置換不可。 |
| `category` | 数値 ID (`"28"` など) または定義済みカテゴリ名 (`"Science & Technology"` など)。 | 任意。未指定時は YouTube の既定値が適用されます。 |
| `language` | BCP-47 パターン (`^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$`)、`ko` や `en-US` など。`localizations` が空でない場合は必須。 | `upload` ではエラー、`validate` では警告 (`--language` や `ytup defaults` で補完可能なため)。 |
| `localizations` | 一意の BCP-47 キー (大文字・小文字を区別せず比較)、かつ `language` とは異なること。各エントリに `title` (1–100 文字、`<>` 不可) と、`description` または `descriptionFile` のいずれか一方 (併用不可、空白のみ不可、1–5,000 文字、`<>` 不可) が必須。 | 各ローカライズ説明文も 5,000 UTF-8 バイト超で警告。同じ `videos.insert` リクエスト内で送信されます (追加クォータ 0)。 |
| `playlist` | 有効な再生リスト ID 形式、`list` クエリパラメーターを含む URL、または YouTube Studio の再生リスト URL (`studio.youtube.com/playlist/<id>/...`)。 | |
| 再生リスト `title` (`ytup playlist`) | `playlist create` では必須。**1～150 文字**、`<`、`>`、および Unicode 行区切り文字 (`U+2028`) は不可。 | 既定およびローカライズの両方の再生リストタイトルに適用されます。 |
| 再生リスト `localizations` (`ytup playlist`) | 一意の BCP-47 キー (大文字・小文字を区別せず比較)、かつ `language` とは異なること。各エントリに `title` (1–150 文字) が必須。`description` / `descriptionFile` は任意 (0–5,000 文字、`<>` 不可)。 | 空でない場合は `language` (`snippet.defaultLanguage`) が必須です。各ローカライズ説明文も 5,000 UTF-8 バイト超で警告します。 |
| 再生リスト `--position` (`add` / `move`) | **1 始まり**の整数 (`1` 以上、`1` = 先頭の動画)。`move` では現在のアイテム数を超えないこと。 | `add` で位置が「現在のアイテム数 + 1」を超える場合は警告します。YouTube Studio で手動 (Manual) 並べ替えの設定が必要です。 |
| `publish.at` | 未来の日時であること (ISO 8601、オフセット省略時はローカル時刻)。`publish.privacy` は `public` または未指定であること。 | YouTube で予約公開できるのは公開動画のみ。UTC RFC 3339 (`Z`) 形式で送信されます。 |
| メタデータファイル (`--meta`) | 有効な JSON/JSONC、最大 **1 MB**、未定義プロパティなし (動画: `ytup.schema.json`、再生リスト: `ytup-playlist.schema.json`)。 | `InputFileGuard` 経由で開かれます。`ytup validate [--playlist]` でローカル検証できます。 |

エラーがあるとコマンドは終了コード `2` で停止します。警告はサマリーの前に表示されますが、アップロード、更新、または再生リストコマンドは停止しません。

## API 呼び出し、スコープ、1日あたりのクォータ

YouTube Data API のクォータは **Google Cloud プロジェクト単位**でカウントされます。

- **`videos.insert` バケット**: 既定で **100 回/日** (2026年6月から別バケット)。`videos.insert` に `localizations` を含めても追加クォータは発生しません。
- **共有日次バケット**: その他の全メソッド合計で **10,000 ユニット/日**。`ytup` は計画ステップごとの正確なクォータ見積もりをサマリーと `--json` 出力に表示します。

| API 呼び出し | 使用スコープ | クォータ |
| --- | --- | --- |
| `channels.list` | `youtube.readonly` または `youtube.force-ssl` | 1 ユニット (サインイン時にチャンネル名とハンドルをキャッシュするため 1 回実行) |
| `videos.insert` | `youtube.upload` または `youtube.force-ssl` | 専用バケット: 100 回/日のうち 1 回 |
| `videos.list` | `youtube.readonly` または `youtube.force-ssl` | 1 ユニット |
| `videos.update` | `youtube.force-ssl` | 50 ユニット |
| `thumbnails.set` | `youtube.upload` または `youtube.force-ssl` | 50 ユニット |
| `captions.list` | `youtube.force-ssl` | 50 ユニット |
| `captions.insert` | `youtube.force-ssl` | 400 ユニット |
| `captions.update` | `youtube.force-ssl` | 450 ユニット |
| `playlists.list` | `youtube.readonly` または `youtube.force-ssl` | 1 ユニット (最大 50 件の 1 ページあたり) |
| `playlists.insert` | `youtube.force-ssl` | 50 ユニット |
| `playlists.update` | `youtube.force-ssl` | 50 ユニット |
| `playlistItems.list` | `youtube.readonly` または `youtube.force-ssl` | 1 ユニット (最大 50 件の 1 ページあたり) |
| `playlistItems.insert` | `youtube.force-ssl` | 50 ユニット |
| `playlistItems.update` | `youtube.force-ssl` | 50 ユニット |
| `playlistItems.delete` | `youtube.force-ssl` | 50 ユニット |

## YouTube API 特有の挙動

- **説明文の上限 (文字数と UTF-8 バイト数)**: 以前の YouTube Data API ドキュメント (2026年11月まで) では 5,000 バイトと記載されていましたが、2026年12月3日更新のリファレンスでは (YouTube ヘルプに合わせて) 動作変更の記録なしに 5,000 文字と記載されています。そのため `ytup` は 5,000 文字超でエラー、5,000 UTF-8 バイト超で警告を出し、YouTube が `invalidDescription` を返した場合は 5,000 バイト以内に短縮するよう案内します。
- **タグのサイレントフィルタリング**: YouTube はフィルタリング前に合計 500 文字制限をチェックし、その後に 100 文字超のタグ、ASCII/Latin-1 の 1 文字タグ、重複タグを黙って破棄します。`ytup` はこれらを事前に警告します。
- **カスタムサムネイルの上限と確認**: 2026年9月14日以降、カスタムサムネイルは最大 50 MB (Movies カテゴリでは 2 MB) まで対応しており、確認済みチャンネルが必要です。YouTube がサムネイルを拒否した場合、`ytup` は対処ヒントを併せて表示します。
- **字幕置換の制限**: `captions.update` はメディアサイズ上限が **20 MiB** (20 MiB 超～100 MiB 以下のファイルは HTTP 503 で失敗) であり、自動音声認識 (`ASR`) トラックへの更新は HTTP 403 で拒否されます。`ytup update` は 20 MiB 制限をローカルで検証し、ASR トラックをスキップします。
- **タイトルのテストと比較 (Title Test & Compare) によるロック**: YouTube Studio でタイトルのテストと比較の実験が進行中の間、`snippet.title` の更新は `UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE` で失敗します。`ytup` はこのエラーに対処ヒントを添えて表示します。
- **予約公開の公開設定**: `status.publishAt` は、`privacyStatus: private` かつ未来の UTC タイムスタンプと組み合わせた場合のみ有効です。
- **再生リスト更新時のフィールド消去**: `playlists.update` では常に `snippet.title` が必須であり、`snippet.description`、`snippet.defaultLanguage`、`localizations` を省略すると該当フィールドが**クリア**されます (`part` から `localizations` を省略した場合も同様)。そのため、`ytup playlist update` は必ず最初に YouTube 上の現在の再生リストを読み取り、未変更のフィールドを再送信します。
- **再生リストのキーワードタグは非推奨**: `playlists.snippet.tags` は非推奨で YouTube に無視されるため、`ytup playlist` は `--tags` を受け付けません。
- **再生リストアイテムの並べ替え (`--position` / `move`)**: `playlistItems.insert`/`update` で `snippet.position` を設定または変更できるのは、YouTube Studio で再生リストの**並べ替え (Ordering)** が**手動 (Manual)** に設定されている場合のみです。既存の `contentDetails.note` の値を保持するため、`ytup playlist move` は `part=snippet` のみを送信します。
- **編集可能な再生リスト**: 更新できるのは標準のユーザー再生リスト (`PL` プレフィックス) と旧お気に入り再生リスト (`FL` プレフィックス) のみで、システム再生リストでは `playlistOperationUnsupported` が返されます。`playlists.delete` は `ytup` から意図的に除外しています。
- **テスト状態の 7 日間トークン失効**: Google の OAuth 同意画面が**テスト (Testing)** 状態の間、リフレッシュトークンは 7 日間で失効します (`invalid_grant`)。`ytup` はこれを検出して `ytup auth login` の再実行を案内します。

## 公開 YouTube Data API v3 で未対応の機能

以下の機能には公開 YouTube Data API v3 のエンドポイントが存在しないため (ディスカバリリビジョン `20261218` および `Google.Apis.YouTube.v3` 1.79.0.4355 で確認済み)、デスクトップ版 YouTube Studio で設定する必要があります。

- 終了画面とカード
- アップロード済み動画のメディアファイルの差し替え (`videos.update` はメディアを受け付けません)
- 吹き替え (多言語) 音声トラック
- 言語別サムネイル
- 言語別タグ
