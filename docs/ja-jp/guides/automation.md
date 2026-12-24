# スクリプトと自動化

`--no-input`、`--yes`、対象コマンド限定の `--dry-run`、機械可読な `--json`、予測可能な終了コードを使って、シェルスクリプト、CI パイプライン、コーディングエージェントから `ytup` を安定して操作できます。

## 非対話実行

機械可読な状態確認とドライランプレビュー:

```bash
ytup auth status --json
ytup validate video.json --json
```

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --dry-run --no-input --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --dry-run --no-input --json
```

非対話での本番実行:

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --no-input --yes --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --no-input --yes --json
```

- `--no-input` はすべてのプロンプトを無効にし、ブラウザーも一切開きません。必須値が不足している場合や未サインインの場合は、終了コード `2` または `3` で終了します。
- 対話ターミナルがない場合や `--json` を指定した場合は、`--yes` (`upload`、`update`、`playlist create`/`update`/`add`/`remove`/`move`) または `--force` (別のクライアント ID を置き換える場合の `auth init`、`auth remove`) を明示的に指定しない限り、破壊的操作や YouTube への実際の書き込みを実行しません。
- **`--no-input` に対応するコマンド**: `auth init`、`auth remove`、`upload`、`update`、およびすべての `playlist` サブコマンド (`list`、`show`、`create`、`update`、`add`、`remove`、`move`)。その他のコマンドは、`--json` 指定時または TTY なしでの実行時に自動的に非対話で動作します (ただし、`auth login` はサインインが必要な場合にユーザーの OAuth 同意のためにブラウザーを開きます)。

## 対象コマンド限定の `--dry-run`

`--dry-run` は、ファイル、状態、または YouTube への変更をプレビューする変更系コマンドでのみサポートされています。

- **対応コマンド**: `upload`、`update`、`playlist create`、`playlist update`、`playlist add`、`playlist remove`、`playlist move`、`auth init`、`auth logout`、`auth remove`、`defaults set`、`defaults clear`。
- **非対応コマンド**: 読み取り専用コマンド (`auth status`、`auth list`、`defaults show`、`playlist list`、`playlist show`、`validate`、`schema`)、および `auth login` (対話的な OAuth フロー)、`auth switch` (アクティブプロファイル参照の単一切り替え)。

ドライラン時のネットワーク通信と書き込みの保証:

- `upload --dry-run`、`playlist create --dry-run`、およびローカルの `auth`/`defaults --dry-run` コマンドは**サインイン不要**で、外部サービスへ接続せず、`~/.ytup` にも一切書き込みません。
- `update --dry-run` および `playlist update`/`add`/`remove`/`move --dry-run` は読み取り権限 (`youtube.readonly`、`update` で動画の字幕を検査する場合は `youtube.force-ssl` も追加) を使用して YouTube の現在値を取得し、変更前後の差分を計算しますが、書き込みは一切行いません。

## 機械可読な `--json`

`schema` (もともと生の JSON Schema を出力するため) を除くすべてのコマンドが `--json` に対応しています。

- インデント付きの単一 UTF-8 JSON オブジェクトを**標準出力**へ書き出し、Spectre のテーブル、ANSI マークアップ、プロンプト、プログレスバーを stdout に混在させません。
- すべてのレスポンスには `command` (例: `"upload"`、`"update"`、`"auth status"`) と `ok` (`true` または `false`) が含まれ、`--dry-run` 対応コマンドでは `dryRun` も含まれます。
- 値が `null` の任意プロパティは省略されます。トークン値、リフレッシュトークン、クライアントシークレットは一切シリアライズされません。
- パースエラー、検証エラー、実行時エラーの場合も、正確なプロセス終了コードを保ったままマスク済みの構造化エラーエンベロープを出力します。

### 例: `ytup validate --json`

```json
{
  "command": "validate",
  "ok": true,
  "file": "/path/to/video.json",
  "issues": []
}
```

### 例: `ytup upload --dry-run --no-input --json`

```json
{
  "command": "upload",
  "ok": true,
  "dryRun": true,
  "profile": "default",
  "alreadyUploaded": false,
  "restart": false,
  "resuming": false,
  "privacy": "unlisted",
  "visibility": "Unlisted",
  "video": {
    "path": "/path/to/demo.mp4",
    "bytes": 10485760
  },
  "metadata": {
    "title": "Building AI apps with .NET",
    "descriptionCharacters": 240,
    "descriptionLines": 8,
    "tags": ["dotnet", "ai"],
    "combinedTagLength": 9,
    "tagsMaxCombinedCharacters": 500,
    "categoryId": "28",
    "category": "28 (Science & Technology)",
    "language": "en",
    "localizations": [],
    "captions": [],
    "privacy": "unlisted",
    "visibility": "Unlisted"
  },
  "steps": [
    {
      "kind": "upload",
      "title": "Upload the video as private",
      "apiCalls": "videos.insert",
      "quotaUnits": 0,
      "scope": "youtube.upload",
      "resumes": false
    },
    {
      "kind": "publish",
      "title": "Publish as unlisted",
      "apiCalls": "videos.list, videos.update",
      "quotaUnits": 51,
      "scope": "youtube.force-ssl"
    }
  ],
  "quota": {
    "units": 51,
    "dailyLimit": 10000,
    "videoInsertCalls": 1,
    "videoInsertDailyLimit": 100
  },
  "authorization": {
    "signedIn": true,
    "requiredScopes": ["youtube.force-ssl", "youtube.upload"],
    "grantedScopes": ["email", "openid", "youtube.force-ssl"],
    "missingScopes": []
  }
}
```

### 例: 構造化エラーレスポンス

`--json` 指定時にコマンドが失敗すると、標準出力にマスク済みのエラーエンベロープ (`ok: false`) を出力し、対応する[終了コード](../reference/commands.md#終了コード)で終了します。

```json
{
  "command": "upload",
  "ok": false,
  "exitCode": 2,
  "error": "Title must be at most 100 characters.",
  "hint": "Run 'ytup --help' for usage.",
  "issues": [
    {
      "severity": "error",
      "field": "title",
      "message": "Title must be at most 100 characters."
    }
  ]
}
```

アップロードや更新の実行時エラーでは `videoId` と `step` も設定される場合があるため、スクリプト側で途中までアップロードされた非公開動画を記録し、後から再開をスケジュールできます。

## 終了コード

| 終了コード | 意味 | スクリプトでの一般的な対応 |
| --- | --- | --- |
| `0` | 成功 (`--dry-run`、「アップロード済み」、「変更なし」を含む)。 | 次の処理へ進みます。 |
| `1` | アップロード・更新・API 呼び出しの失敗、または確認プロンプトでの拒否。 | `error`/`step`/`videoId` を確認し、修正後に再実行して再開します。 |
| `2` | メタデータやオプションの不正、必須値の不足、または `--yes`/`--force` の指定漏れ。 | `issues` を修正するか、明示的な確認フラグを追加します。 |
| `3` | サインインが必要、またはサインイン失敗 (テスト状態アプリの 7 日間トークン失効を含む)。 | `ytup auth login` で再認証します。 |
| `130` | Ctrl+C または SIGTERM によるキャンセル。 | 後から安全に再実行して再開できます。 |

## 環境変数

- `YTUP_HOME`: `~/.ytup` を上書きする絶対パス (分離された CI ワークスペースやテストに便利です)。
- `YTUP_PROFILE`: 現在のシェルにおけるアクティブプロファイルを上書きします。
- `YTUP_CLIENT_SECRET`: OAuth の `client_secret.json` パスを上書きします。

AI コーディングエージェントとの連携については、[AI エージェントでの利用](ai-agent-skills.md)を参照してください。
