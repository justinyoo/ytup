# コマンドとオプション

`ytup` のすべてのコマンド、オプション、環境変数、終了コードの完全な CLI リファレンスです。

## コマンド一覧

各コマンドを選択すると専用のオプションと動作を確認できます。共通フラグ (`--json`、`--dry-run`、`--no-input`、`--profile`、`--client-secret`) は[共通オプション](#共通オプション)にまとめて記載しています。

| コマンド | 概要 |
| --- | --- |
| [`ytup auth init`](#ytup-auth-init) | デスクトップ アプリ用 OAuth `client_secret.json` を所有者のみ読み取り可能な権限でインストールします。 |
| [`ytup auth login`](#ytup-auth-login) | 指定プロファイルでブラウザーから Google にサインインします。 |
| [`ytup auth switch`](#ytup-auth-switch) | アクティブプロファイルを切り替えます。 |
| [`ytup auth list`](#ytup-auth-list) | プロファイル一覧、アクティブ印 (`*`)、アカウント、チャンネル、既定値を表示します。 |
| [`ytup auth status`](#ytup-auth-status) | プロファイルの OAuth クライアント、ファイル権限、サインイン状態、既定値を確認します。 |
| [`ytup auth logout`](#ytup-auth-logout) | Google 側のアクセス権を取り消してローカルのトークンを削除します (既定値とクライアントファイルは保持)。 |
| [`ytup auth remove`](#ytup-auth-remove) | プロファイルのアクセス権を取り消し、ローカルフォルダーごと完全に削除します。 |
| [`ytup defaults [show]`](#ytup-defaults-show) | プロファイルに設定されたアップロード既定値を表示します。 |
| [`ytup defaults set`](#ytup-defaults-set) | 検証済みのプロファイル別アップロード既定値を設定・マージします。 |
| [`ytup defaults clear`](#ytup-defaults-clear) | プロファイルのアップロード既定値をすべて、または項目指定でクリアします。 |
| [`ytup upload`](#upload-コマンド) | ローカル検証、自動再開対応の非公開アップロード、各種アセットの添付、公開または予約公開を実行します。 |
| [`ytup update`](#update-コマンド) | YouTube の現在値を読み取り、変更前後の差分をプレビューしたうえでアップロード済み動画を編集します。 |
| [`ytup playlist list`](#ytup-playlist-list) | サインイン中のチャンネルが所有する再生リストを一覧表示します。 |
| [`ytup playlist show`](#ytup-playlist-show) | 再生リストのメタデータ、ローカライズ、および任意で動画アイテムを表示します。 |
| [`ytup playlist create`](#ytup-playlist-create) | タイトル、説明文、公開設定、言語、ローカライズを指定して新しい再生リストを作成します。 |
| [`ytup playlist update`](#ytup-playlist-update) | 再生リストの現在値を読み取り、差分をプレビューしたうえでメタデータやローカライズを編集します。 |
| [`ytup playlist add`](#ytup-playlist-add) | 1 本以上の動画を再生リストに追加します (任意で 1 始まりの位置を指定可能)。 |
| [`ytup playlist remove`](#ytup-playlist-remove) | 動画 ID または再生リストのアイテム ID を指定して再生リストから 1 本以上の動画を削除します。 |
| [`ytup playlist move`](#ytup-playlist-move) | 手動並べ替えの再生リスト内で動画を新しい 1 始まりの位置に移動します。 |
| [`ytup validate`](#validate-コマンド) | 動画または再生リストの JSON メタデータファイルをそれぞれのスキーマと YouTube の制限に対してローカルで検証します。 |
| [`ytup schema`](#schema-コマンド) | 動画または再生リストのメタデータファイル用の JSON Schema を標準出力に表示するか、ファイルに書き出します。 |

## 共通オプション

| オプション | 対象コマンド | 備考 |
| --- | --- | --- |
| `--help`、`-h`、`-?` | 全コマンド | コマンドの使い方を表示して終了します。 |
| `--verbose` | 全コマンド | 詳細な診断ログを出力します (トークンやシークレットは引き続きマスクされます)。 |
| `--version` | ルート (`ytup`) | インストールされている CLI のバージョンを表示します (`ytup --version`)。 |
| `--json` | `schema` 以外すべて | 機械可読な JSON を標準出力に書き出します ([スクリプトと自動化](../guides/automation.md#機械可読な---json)を参照)。 |
| `--dry-run` | 変更系コマンド | `auth init`、`auth logout`、`auth remove`、`defaults set`、`defaults clear`、`upload`、`update`、および `playlist create`/`update`/`add`/`remove`/`move` で書き込みを行わずに変更をプレビューします。 |
| `--no-input` | `auth init`、`auth remove`、`upload`、`update`、`playlist *` | プロンプト表示やブラウザー起動を一切行いません。必須値や確認フラグが不足している場合は終了コード `2` または `3` で終了します。 |
| `--profile <name>` | プロファイル対応コマンド | `auth` (`list` を除く)、`defaults`、`upload`、`update`、`playlist` の対象プロファイル (ケバブケース)。`auth switch` と `auth remove` では必須です。[`YTUP_PROFILE`](#環境変数) を上書きします。 |
| `--client-secret <path>` | OAuth 系コマンドおよび `validate` | `auth login`/`status`/`logout`/`remove`、`upload`、`update`、`playlist`、`validate` で使用するデスクトップ アプリ用 `client_secret.json` のパス。[`YTUP_CLIENT_SECRET`](#環境変数) を上書きします (`auth init` は位置引数を使用)。 |

## `auth` コマンド

デスクトップ アプリ用 OAuth クライアントファイル、Google サインイン、名前付きプロファイルを管理します。

### `ytup auth init`

使用法: `ytup auth init [file]`

ダウンロードした OAuth クライアントファイルを `~/.ytup/client_secret.json` (`--profile` 指定時は `~/.ytup/profiles/<name>/client_secret.json`) に所有者のみ読み取り可能な権限でインストールし、元のダウンロードファイルを削除します。`[file]` を省略した場合、ダウンロードフォルダー内の最新 `client_secret*.json` のインストールを提案するか、既にインストール済みのクライアントファイルの権限を修正します。

| オプション | 備考 |
| --- | --- |
| `[file]` | ダウンロードしたデスクトップ アプリ用 OAuth JSON ファイルのパス (任意)。 |
| `--keep` | インストール後に元のダウンロードファイルを削除せず残します。 |
| `--force` | 別のクライアント ID を確認なしで置き換えます (影響を受けるローカルサインインは削除されます)。 |

**共通オプション**: `--profile`、`--no-input`、`--dry-run`、`--json` ([共通オプション](#共通オプション)を参照)。

### `ytup auth login`

使用法: `ytup auth login`

指定プロファイルでブラウザーから Google にサインインします。既定では `youtube.force-ssl`、`openid`、`email` を要求します。初回サインイン時にはプロファイル名 (既定値: `default`) の入力を求めます。

| オプション | 備考 |
| --- | --- |
| `--switch` | サインイン直後にこのプロファイルをアクティブにします。 |
| `--upload-only` | 最小権限の `youtube.upload` + `youtube.readonly` を要求します (非公開アップロード、サムネイル、および字幕なしの読み取り専用 `update --dry-run` に対応)。 |
| `--force` | プロファイルがすでにサインイン済みでも確認なしで再サインインします。 |
| `--timeout <seconds>` | ブラウザーサインインの 5 分タイムアウトを上書きします (`10`～`3,600` 秒)。 |

**共通オプション**: `--profile`、`--json`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup auth switch`

使用法: `ytup auth switch --profile <name>`

既存のプロファイルをアクティブプロファイルに設定します。

**共通オプション**: `--profile` (必須)、`--json` ([共通オプション](#共通オプション)を参照)。

### `ytup auth list`

使用法: `ytup auth list`

既存プロファイルの一覧を表示し、アクティブプロファイルに `*` を付け、サインイン状態、Google アカウント、YouTube チャンネル、OAuth クライアントの参照元、設定済み既定値を示します。

- **共通オプション**: `--json` ([共通オプション](#共通オプション)を参照)。

### `ytup auth status`

使用法: `ytup auth status`

アクティブ (または指定) プロファイルのクライアントシークレットファイル、権限警告、サインイン状態、Google アカウント、YouTube チャンネル、付与済み権限、アップロード既定値のサマリーを表示します。トークン値は一切表示されません。

- **共通オプション**: `--profile`、`--json`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup auth logout`

使用法: `ytup auth logout`

1 つのプロファイル (または `--all` 指定時はサインイン済みの全プロファイル) について Google 側のアクセス権を取り消し、ローカルのトークンを削除します。アップロード既定値と OAuth クライアントファイルは保持されます。

| オプション | 備考 |
| --- | --- |
| `--all` | サインイン済みのすべてのプロファイルを一括サインアウトします (`--profile` とは併用不可)。 |
| `--no-revoke` | Google 側の認可を取り消さず、ローカルのトークンのみを削除します。 |

**共通オプション**: `--profile`、`--dry-run`、`--json`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup auth remove`

使用法: `ytup auth remove --profile <name>`

指定したプロファイル (`default` を含む) を完全に削除します。トークンの取り消し・削除に加え、ローカルフォルダー (アップロード既定値、保存済み進捗、プロファイル別 OAuth クライアント) を削除します。削除したプロファイルがアクティブだった場合は、残りの先頭プロファイルへ切り替えるか、アクティブ選択をクリアします。

| オプション | 備考 |
| --- | --- |
| `--profile <name>` | 必須。削除するプロファイル名。 |
| `--force` | 確認プロンプトをスキップします。 |
| `--no-revoke` | Google 側の認可を取り消さず、ローカルファイルのみを削除します。 |

**共通オプション**: `--no-input`、`--dry-run`、`--json`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

## `defaults` コマンド

再利用可能なプロファイル別アップロード既定値を管理します (`ytup upload` のみに適用され、`ytup update` には適用されません)。

### `ytup defaults show`

使用法: `ytup defaults [show]`

アクティブまたは指定プロファイルに設定されているアップロード既定値を表示します (`show` は省略可能)。

- **共通オプション**: `--profile`、`--json` ([共通オプション](#共通オプション)を参照)。

### `ytup defaults set`

使用法: `ytup defaults set [default options]`

プロファイルのアップロード既定値を設定・マージします (保存前に検証されます)。省略したフィールドは既存値が維持され、`--description` を設定すると保存済みの `--description-file` が置き換わります (逆も同様)。

- **指定可能なフィールドオプション**: `--description` (`-d`)、`--description-file`、`--tags`、`--category`、`--language`、`--playlist`、`--privacy`、`--made-for-kids`、`--synthetic-media`、`--embeddable`、`--public-stats-viewable`、`--license` (値のルールは[`upload` コマンド](#upload-コマンド)と同じ)。
- **共通オプション**: `--profile`、`--dry-run`、`--json` ([共通オプション](#共通オプション)を参照)。

### `ytup defaults clear`

使用法: `ytup defaults clear [--all | <field flags>]`

プロファイルのアップロード既定値をすべて、または指定したフィールドのみクリアします。

| オプション | 備考 |
| --- | --- |
| `--all` | プロファイルに保存されているすべてのアップロード既定値をクリアします。 |
| `<field flags>` | クリア対象とする 1 つ以上のフィールドフラグ: `--description`、`--description-file`、`--tags`、`--category`、`--language`、`--playlist`、`--privacy`、`--made-for-kids`、`--synthetic-media`、`--embeddable`、`--public-stats-viewable`、`--license`。 |

**共通オプション**: `--profile`、`--dry-run`、`--json` ([共通オプション](#共通オプション)を参照)。

## `upload` コマンド

使用法: `ytup upload [options]`

入力を検証してサマリー (プロファイル、アカウント、チャンネル、ステップ、クォータ) を表示し、ステップ単位の再開に対応した非公開アップロードを実行したあと、サムネイル、字幕、再生リストを適用し、最後に公開または予約公開します。

すべての入力を明示し、`--tags` や `--caption` に渡した値が動画パスとして誤解釈されないよう、`--video` (`-v`) は位置引数ではなく名前付きオプションとしています。対応する `--meta` JSON フィールドについては[JSON メタデータとスキーマ](metadata-schema.md#スキーマフィールド)を参照してください。

| オプション | 備考 |
| --- | --- |
| `--video`、`-v` `<file>` | コマンドラインでは任意 (JSON ファイルまたは対話プロンプトから指定可能)。 |
| `--meta`、`-m` `<file>` | JSON メタデータファイル。ファイル内の相対パスはそのフォルダー基準で解決されます。 |
| `--title`、`-t` | 1～100 文字 (`<` と `>` は使用不可)。 |
| `--description`、`-d` | 最大 5,000 文字 (`<` と `>` は使用不可)。 |
| `--description-file` `<file>` | 説明文を記載したテキストファイル (`.txt`、`.md`、最大 64 KB)。 |
| `--tags` `<tags>` | カンマ区切りまたはスペース区切り (繰り返し指定可能)。メタデータファイルのタグを置き換えます。 |
| `--category` | カテゴリ ID (`"28"`) または定義済みのカテゴリ名 (`"Science & Technology"`)。 |
| `--language` | BCP-47 コード (`ko` や `en-US` など)。`snippet.defaultLanguage` と `snippet.defaultAudioLanguage` の両方に設定されます。`localizations` 指定時は必須です。 |
| `--localized-title` `<lang>=<title>` | スペース区切りの複数値またはフラグの繰り返し指定が可能。1～100 文字 (`<` と `>` は使用不可)。`--meta` と言語単位でマージされます。 |
| `--localized-description` `<lang>=<text>` | スペース区切りの複数値またはフラグの繰り返し指定が可能。1～5,000 文字 (`<` と `>` は使用不可)。`--meta` と言語単位でマージされます。同一言語で `--localized-description-file` と併用できません。 |
| `--localized-description-file` `<lang>=<file>` | スペース区切りの複数値またはフラグの繰り返し指定が可能。ローカライズ説明文を記載したテキストファイル (`.txt`、`.md`)。`--meta` と言語単位でマージされます。同一言語で `--localized-description` と併用できません。 |
| `--thumbnail` `<file>` | `.jpg`、`.jpeg`、または `.png`、最大 50 MB (Movies カテゴリでは 2 MB)。確認済みチャンネルが必要です。 |
| `--caption` `<lang>=<file>` | スペース区切りの複数値 (`en=en.srt ko=ko.vtt`) またはフラグの繰り返し指定が可能。メタデータファイルの同一言語トラックを置き換えます。 |
| `--playlist` | 再生リスト ID または `list=` を含む再生リスト URL。 |
| `--privacy` | `private` (既定値)、`unlisted`、または `public`。アップロード自体は最終ステップまで常に `private` です。 |
| `--publish-at` `<datetime>` | ISO 8601 形式の日時 (例: `2028-01-15T09:00:00+09:00`、オフセット省略時はローカル時刻)。公開動画の予約公開を設定します。 |
| `--made-for-kids` `<bool>` | `true` または `false`。未指定の場合は送信されません。 |
| `--synthetic-media` `<bool>` | AI 開示 (`true` または `false`)。未指定の場合は送信されません。 |
| `--embeddable` `<bool>` | `true` または `false`。未指定の場合は送信されません。 |
| `--public-stats-viewable` `<bool>` | `true` または `false`。未指定の場合は送信されません。 |
| `--license` | `youtube` または `creativeCommon`。未指定の場合は送信されません。 |
| `--yes`、`-y` | 確認プロンプトをスキップします。 |
| `--restart` | 選択中プロファイルにおけるこの動画ファイルの保存済み進捗を破棄し、新規アップロードを開始します。 |

**共通オプション**: `--no-input`、`--dry-run` (サインインもアップロードも行わずに検証と計画表示を実施)、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

## `update` コマンド

使用法: `ytup update [options]`

YouTube から現在値を読み取り、変更前後の差分とクォータ見積もりを表示したうえで、アップロード済み動画のメタデータ、ローカライズ、サムネイル、字幕、再生リスト、公開設定を編集します。対応する `--meta` JSON フィールドについては[JSON メタデータとスキーマ](metadata-schema.md#スキーマフィールド)を参照してください。

| オプション | 備考 |
| --- | --- |
| `--video-id` `<id-or-url>` | 11 文字の YouTube 動画 ID または URL (`youtu.be`、`watch?v=`、`shorts/`、`live/`、`embed/`、Studio URL)。 |
| `--video`、`-v` `<file>` | 選択中プロファイルで以前に `ytup` でアップロードしたローカル動画ファイル。保存済み進捗から動画 ID を解決します。 |
| `--meta`、`-m` `<file>` | JSON メタデータファイル。相対パスはそのフォルダー基準で解決され、CLI オプションが値を上書きします。 |
| `--title`、`-t` | 新しいタイトル: 1～100 文字 (`<` と `>` は使用不可)。 |
| `--description`、`-d` | 新しい説明文: 最大 5,000 文字 (`<` と `>` は使用不可)。 |
| `--description-file` `<file>` | 新しい説明文を `.txt` または `.md` ファイルから読み込みます。 |
| `--clear-description` | 既存の説明文をクリアします。 |
| `--tags` `<tags>` | タグを置き換えます (カンマ区切りまたはスペース区切り、繰り返し指定可能)。 |
| `--clear-tags` | 既存のタグをすべてクリアします。 |
| `--category` | カテゴリ ID または定義済みのカテゴリ名。 |
| `--language` | 既定の BCP-47 言語コード (`snippet.defaultLanguage` および `snippet.defaultAudioLanguage`)。 |
| `--localized-title` `<lang>=<title>` | 言語単位でローカライズタイトルをマージします (繰り返し指定可能)。 |
| `--localized-description` `<lang>=<text>` | 言語単位でローカライズ説明文をマージします (繰り返し指定可能)。 |
| `--localized-description-file` `<lang>=<file>` | ローカライズ説明文を `.txt` または `.md` ファイルから読み込みます (繰り返し指定可能)。 |
| `--remove-localization` `<lang>` | BCP-47 言語コードを指定してローカライズを削除します (繰り返し指定可能)。 |
| `--thumbnail` `<file>` | 新しいカスタムサムネイルをアップロードします (`.jpg`、`.jpeg`、`.png`、最大 50 MB、Movies は 2 MB)。確認済みチャンネルが必要です。 |
| `--force-thumbnail` | 保存済みフィンガープリントと一致する場合でも `--meta` のサムネイルを再アップロードします。 |
| `--caption` `<lang>=<file>` | 字幕トラックを追加するか、該当言語の一致する非 ASR トラックを置換します (置換時は最大 20 MiB、繰り返し指定可能)。 |
| `--playlist` `<playlist>` | 1 つ以上の再生リスト (ID または URL、繰り返し指定可能) に動画を追加します (既に登録済みの場合はスキップ)。 |
| `--remove-playlist` `<playlist>` | 1 つ以上の再生リスト (ID または URL、繰り返し指定可能) から動画を削除します。 |
| `--privacy` | `private`、`unlisted`、または `public`。`--publish-at` を同時に指定しない限り既存の予約公開をキャンセルします。 |
| `--publish-at` `<datetime>` | 未来の日時で公開を予約します (ISO 8601、オフセット省略時はローカル時刻)。 |
| `--made-for-kids` `<bool>` | 子ども向け動画かどうかを申告します (`true` または `false`)。 |
| `--synthetic-media` `<bool>` | リアルな改変または合成 (AI 生成) コンテンツの開示 (`true` または `false`)。 |
| `--embeddable` `<bool>` | 他のサイトへの動画の埋め込みを許可するか (`true` または `false`)。 |
| `--public-stats-viewable` `<bool>` | 拡張統計情報を公開するか (`true` または `false`)。 |
| `--license` | `youtube` または `creativeCommon`。 |
| `--yes`、`-y` | 確認プロンプトをスキップします (`--no-input` または `--json` で実際の書き込みを適用する際に必須)。 |

**共通オプション**: `--no-input`、`--dry-run` (読み取り権限でサインインし、書き込まずに差分を表示)、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

## `playlist` コマンド

YouTube 再生リストを一覧表示、確認、作成、更新し、動画アイテムを管理します。再生リストの削除 (`playlists.delete`) は意図的に除外しています。

### `ytup playlist list`

使用法: `ytup playlist list [options]`

サインイン中のチャンネルが所有する再生リストを一覧表示します (`playlists.list`、`youtube.readonly`、50 件ごとの 1 ページあたり 1 クォータユニット)。

| オプション | 備考 |
| --- | --- |
| `--privacy` | 公開設定で再生リストを絞り込みます (`private`、`unlisted`、または `public`)。 |
| `--limit` `<count>` | 取得する再生リストの最大件数 (`1` 以上)。 |

**共通オプション**: `--no-input`、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup playlist show`

使用法: `ytup playlist show [options]`

再生リストのメタデータ、ローカライズ、および任意で動画アイテムを表示します (`playlists.list`、1 ユニット、`youtube.readonly`)。

| オプション | 備考 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 再生リスト ID、`youtube.com/playlist?list=<id>`、または `studio.youtube.com/playlist/<id>/videos`。省略した場合は対話プロンプトで入力を求めます。 |
| `--items` | 再生リスト内の動画アイテム (`playlistItems.list`、50 件ごとの 1 ページあたり 1 ユニット) を 1 始まりの位置とアイテム ID 付きで表示します。 |
| `--limit` `<count>` | 取得するアイテムの最大件数 (`1` 以上、`--items` の指定が必要)。 |

**共通オプション**: `--no-input`、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup playlist create`

使用法: `ytup playlist create [options]`

新しい再生リストを作成します (`playlists.insert`、50 クォータユニット、`youtube.force-ssl`)。

| オプション | 備考 |
| --- | --- |
| `--meta`、`-m` `<file>` | 再生リスト用の JSON メタデータファイル (`ytup-playlist.schema.json`)。ファイル内の相対パスはそのフォルダー基準で解決されます。CLI オプションが値を上書きします。 |
| `--title`、`-t` | 必須 (または `--meta` / プロンプトから指定)。1～150 文字 (`<`、`>`、`U+2028` は使用不可)。 |
| `--description`、`-d` | 最大 5,000 文字 (`<` と `>` は使用不可)。 |
| `--description-file` `<file>` | 説明文を `.txt` または `.md` ファイル (最大 64 KB) から読み込みます。 |
| `--privacy` | `private` (既定値)、`unlisted`、または `public`。 |
| `--language` | 既定の BCP-47 言語コード (`snippet.defaultLanguage`)。ローカライズを設定する場合は必須です。 |
| `--localized-title` `<lang>=<title>` | ローカライズタイトル (1～150 文字)。スペース区切りの複数値またはフラグの繰り返し指定が可能で、`--meta` と言語単位でマージされます。 |
| `--localized-description` `<lang>=<text>` | 任意のローカライズ説明文 (最大 5,000 文字)。スペース区切りの複数値またはフラグの繰り返し指定が可能で、`--meta` と言語単位でマージされます。 |
| `--localized-description-file` `<lang>=<file>` | ローカライズ説明文を `.txt` または `.md` ファイルから読み込みます。スペース区切りの複数値またはフラグの繰り返し指定が可能で、`--meta` と言語単位でマージされます。 |
| `--yes`、`-y` | 確認プロンプトをスキップします (`--no-input` または `--json` での実際の書き込み時に必須)。 |

**共通オプション**: `--no-input`、`--dry-run` (サインインも書き込みも行わずにローカル検証と計画表示を実施)、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup playlist update`

使用法: `ytup playlist update [options]`

YouTube から現在値を読み取り (`playlists.list`、1 ユニット、`youtube.readonly`)、変更前後の差分をプレビューし、未変更の `description`、`defaultLanguage`、`localizations` を保持したうえで再生リストを更新します (`playlists.update`、50 ユニット、`youtube.force-ssl`)。

| オプション | 備考 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 再生リスト ID または URL。省略した場合は対話プロンプトで入力を求めます。 |
| `--meta`、`-m` `<file>` | 再生リスト用の JSON メタデータファイル (`ytup-playlist.schema.json`)。相対パスはそのフォルダー基準で解決されます。CLI オプションが値を上書きし、`"description": ""` または `"language": ""` を指定すると該当フィールドがクリアされます。 |
| `--title`、`-t` | 新しいタイトル: 1～150 文字 (`<`、`>`、`U+2028` は使用不可)。 |
| `--description`、`-d` | 新しい説明文: 最大 5,000 文字 (`<` と `>` は使用不可)。 |
| `--description-file` `<file>` | 新しい説明文を `.txt` または `.md` ファイルから読み込みます。 |
| `--clear-description` | 既存の説明文をクリアします。 |
| `--privacy` | `private`、`unlisted`、または `public`。 |
| `--language` | 既定の BCP-47 言語コード (`snippet.defaultLanguage`)。 |
| `--clear-language` | 既定言語をクリアします (ローカライズが 1 件も残っていない場合のみ許可)。 |
| `--localized-title` `<lang>=<title>` | 言語単位でローカライズタイトルをマージします。スペース区切りの複数値またはフラグの繰り返し指定が可能です。 |
| `--localized-description` `<lang>=<text>` | 言語単位でローカライズ説明文をマージします。スペース区切りの複数値またはフラグの繰り返し指定が可能です。 |
| `--localized-description-file` `<lang>=<file>` | ローカライズ説明文を `.txt` または `.md` ファイルから読み込みます。スペース区切りの複数値またはフラグの繰り返し指定が可能です。 |
| `--remove-localization` `<lang>` | BCP-47 言語コードを指定してローカライズを削除します。スペース区切りの複数値またはフラグの繰り返し指定が可能です。 |
| `--yes`、`-y` | 確認プロンプトをスキップします (`--no-input` または `--json` での実際の書き込み時に必須)。 |

**共通オプション**: `--no-input`、`--dry-run` (`youtube.readonly` で読み取り、書き込まずに差分を表示)、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup playlist add`

使用法: `ytup playlist add [options]`

再生リストを確認し (`playlists.list` と `playlistItems.list`、`youtube.readonly`)、1 本以上の動画を追加します (`playlistItems.insert`、追加する動画 1 本あたり 50 ユニット、`youtube.force-ssl`)。

| オプション | 備考 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 対象の再生リスト ID または URL。省略した場合は対話プロンプトで入力を求めます。 |
| `--video-id` `<id-or-url>` | 1 本以上の YouTube 動画 ID または URL。スペース区切りの複数値またはフラグの繰り返し指定が可能で、`--allow-duplicates` を指定しない限り、再生リストに既に含まれている動画はスキップされます。 |
| `--position` `<number>` | 任意の 1 始まりの挿入位置 (`1` = 先頭の動画)。YouTube Studio で手動 (Manual) 並べ替えの設定が必要です。複数の動画は `<number>` から順に挿入されます。 |
| `--allow-duplicates` | 再生リストに既に含まれている動画でも重複して追加します。 |
| `--yes`、`-y` | 確認プロンプトをスキップします (`--no-input` または `--json` での実際の書き込み時に必須)。 |

**共通オプション**: `--no-input`、`--dry-run` (`youtube.readonly` で読み取り、書き込まずに追加内容をプレビュー)、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup playlist remove`

使用法: `ytup playlist remove [options]`

再生リストを確認し (`playlists.list` と `playlistItems.list`、`youtube.readonly`)、1 本以上の動画を切り離します (`playlistItems.delete`、1 アイテムあたり 50 ユニット、`youtube.force-ssl`)。動画本体や再生リスト自体は削除しません。

| オプション | 備考 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 対象の再生リスト ID または URL。省略した場合は対話プロンプトで入力を求めます。 |
| `--video-id` `<id-or-url>` | 再生リストから削除する 1 本以上の動画 ID または URL。スペース区切りの複数値またはフラグの繰り返し指定が可能です。 |
| `--item-id` `<item-id>` | 削除する特定の再生リストアイテム ID (`playlist show --items` で取得)。スペース区切りの複数値またはフラグの繰り返し指定が可能です。 |
| `--yes`、`-y` | 確認プロンプトをスキップします (`--no-input` または `--json` での実際の書き込み時に必須)。 |

**共通オプション**: `--no-input`、`--dry-run` (`youtube.readonly` で読み取り、書き込まずに削除内容をプレビュー)、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

### `ytup playlist move`

使用法: `ytup playlist move [options]`

再生リストのアイテムを読み取り (`playlists.list` と `playlistItems.list`、`youtube.readonly`)、手動並べ替えの再生リスト内で 1 本の動画を新しい 1 始まりの位置に移動します (`playlistItems.update`、`part=snippet`、50 ユニット、`youtube.force-ssl`)。

| オプション | 備考 |
| --- | --- |
| `--playlist-id` `<id-or-url>` | 対象の再生リスト ID または URL。省略した場合は対話プロンプトで入力を求めます。 |
| `--video-id` `<id-or-url>` | 移動する動画の ID または URL。`--item-id` とは併用できません。 |
| `--item-id` `<item-id>` | 移動する特定の再生リストアイテム ID (`playlist show --items` で取得)。同じ動画が再生リスト内に複数回含まれている場合は必須です。 |
| `--position` `<number>` | 移動先の 1 始まりの位置 (`1` = 先頭の動画)。YouTube Studio で手動 (Manual) 並べ替えの設定が必要です。 |
| `--yes`、`-y` | 確認プロンプトをスキップします (`--no-input` または `--json` での実際の書き込み時に必須)。 |

**共通オプション**: `--no-input`、`--dry-run` (`youtube.readonly` で読み取り、書き込まずに位置変更をプレビュー)、`--json`、`--profile`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

## `validate` コマンド

使用法: `ytup validate [--playlist] <meta.json>`

サインインも YouTube への通信も行わずに、動画または再生リストのメタデータファイルをそれぞれのスキーマと YouTube の制限に対してローカルで検証します。

| 引数 / オプション | 備考 |
| --- | --- |
| `<meta.json>` | 必須。検証する JSON メタデータファイルのパス。 |
| `--playlist` | 動画メタデータではなく、再生リスト用スキーマ (`ytup-playlist.schema.json`) と再生リストの制限に対して検証します。 |

**共通オプション**: `--json`、`--client-secret` ([共通オプション](#共通オプション)を参照)。

## `schema` コマンド

使用法: `ytup schema [--playlist] [--output <file>]`

動画または再生リストのメタデータファイル用の JSON Schema を標準出力に表示するか、ファイルに書き出します。

| オプション | 備考 |
| --- | --- |
| `--playlist` | 動画メタデータ用スキーマではなく、再生リストメタデータ用スキーマ (`ytup-playlist.schema.json`) を出力します。 |
| `--output`、`-o` `<file>` | 生成したスキーマを標準出力ではなく `<file>` に書き出します。 |

**共通オプション**: `--help`、`--verbose` (`--json` と `--dry-run` は非対応。[共通オプション](#共通オプション)を参照)。

## 環境変数

| 変数 | CLI による上書き | 用途 |
| --- | --- | --- |
| `YTUP_HOME` | — | 既定の `~/.ytup` (Windows では `%USERPROFILE%/.ytup`) 設定フォルダーを上書きする絶対パス。 |
| `YTUP_PROFILE` | [`--profile`](#共通オプション) | `config.json` に保存されたアクティブプロファイルを上書きします。 |
| `YTUP_CLIENT_SECRET` | [`--client-secret`](#共通オプション) | プロファイル別および共有のインストール済み `client_secret.json` ファイルを上書きします。 |

## 終了コード

| 終了コード | 意味 |
| --- | --- |
| `0` | 成功 (`--dry-run`、「アップロード済み」、「変更なし」を含む)。 |
| `1` | アップロード、更新、または API 呼び出しの失敗、または確認プロンプトでの拒否。 |
| `2` | メタデータやオプションの不正、必須値の不足、または非対話実行時の `--yes` や `--force` の未指定。 |
| `3` | サインインが必要、またはサインイン失敗。 |
| `130` | Ctrl+C または SIGTERM によるキャンセル。 |

## オプションの並び順

`--help` ではコマンドとオプションをアルファベット順ではなくタスク順で表示します ([clig.dev](https://clig.dev/#help)および `dotnet` の規約に準拠。System.CommandLine は宣言順を保持します)。

1. 位置引数 (専用セクションに表示)。
2. 主要オプション (メタデータファイル順: 対象/メタデータ、詳細、ローカライズ、添付アセット、公開設定)。
3. 多くの実行で未指定のままにする詳細オプション (`--made-for-kids` などのステータス申告)。
4. 実行制御 (`--no-input`、`--yes`、`--dry-run`、`--restart`、`--force`、`--json`)。
5. セットアップ上書き (`--profile`、`--client-secret`)。
6. 自動追加される共通オプション (`--help`、`-h`、`-?`、ルートの `--version`、`--verbose`)。

トップレベルコマンドは利用順に並んでいます (`auth`、`defaults`、`upload`、`update`、`playlist`、その後にヘルパーの `validate` と `schema`)。
