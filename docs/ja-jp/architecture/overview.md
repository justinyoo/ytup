# アーキテクチャ概要

`ytup` の設計目標、リポジトリ構成、アップロードおよび更新パイプライン、キャンセル処理、再開状態、機械可読な自動化の内部設計、テストカバレッジを解説します。

## 目標とスコープ

`ytup` は、ターミナルから YouTube 動画のアップロード、更新、公開を行うための .NET 11 コマンドラインツールです (.NET グローバルツールおよび Node.js ネイティブバイナリ npm パッケージとして配布され、専用 AI エージェントスキルも同梱しています)。

主な設計目標:

- 動画アップロード、サムネイル・字幕・再生リストの適用、公開または予約公開を 1 コマンドで完結させます。
- 先行するすべてのステップが成功するまで動画を**非公開 (private)** のまま保ちます。
- 失敗または中断したステップから再実行時に再開でき、アカウント/チャンネルのプロファイル単位で進捗を分離します。
- 読み取り・マージ・書き込みの差分ベース処理 (`ytup update`) により、無関係なフィールドを壊さず安全にアップロード済み動画を編集します。
- API クォータを消費する前に YouTube の制限に対してローカル検証します。
- 人間向けの操作 (対話プロンプト、CLI オプション、JSON メタデータ) と、スクリプト/エージェント向けの自動化 (`--no-input`、`--yes`、対象コマンド限定の `--dry-run`、`--json`) の両方をサポートします。
- 同種のツールで見られる OAuth、トークン保存、ファイル処理の脆弱性を回避します ([セキュリティ設計](security.md)を参照)。

スコープ外: MCP サーバー、アップロード済み動画のメディアファイル差し替え、終了画面、カード、吹き替え (多言語) 音声トラック、言語別サムネイル、言語別タグ ([公開 YouTube Data API v3 で未対応の機能](../reference/limits-and-quota.md#公開-youtube-data-api-v3-で未対応の機能)を参照)。

## リポジトリ構成

```mermaid
flowchart TB
    subgraph Agents["AI エージェントスキル - skills/"]
        Skills["ytup-setup, ytup-prepare, ytup-upload, ytup-update"]
        Manifests["各エージェント向けプラグイン・マーケットプレイスマニフェスト"]
    end
    subgraph Npm["npm 配布 - npm/"]
        Launcher["ytup.js Node.js ランチャー"]
    end
    subgraph Cli["YouTubeUpload.Cli - dotnet tool"]
        Cmd["System.CommandLine コマンド"]
        Ui["Spectre.Console プロンプト・テーブル・進捗表示"]
        JsonOut["ソース生成 --json DTO"]
    end
    subgraph Core["YouTubeUpload.Core"]
        Meta["Metadata: モデル、JSON コンテキスト、スキーマ、マージ、検証"]
        Prof["Profiles: 命名、設定、ID 情報、アップロード既定値"]
        Up["Upload: プランナー、オーケストレーター、状態ストア、IYouTubeClient"]
        Upd["Update: パッチ、バリデーター、プランナー、オーケストレーター"]
        Sec["Security: アプリパス、保護ファイル、InputFileGuard、マスク処理"]
        Auth["Auth: Google OAuth、トークンストア、クライアントシークレット"]
        Api["Api: GoogleYouTubeClient"]
    end
    Skills --> Launcher
    Skills --> Cmd
    Launcher --> Cmd
    Cmd --> Ui
    Cmd --> JsonOut
    Cmd --> Meta
    Cmd --> Prof
    Cmd --> Up
    Cmd --> Upd
    Cmd --> Auth
    Upd --> Up
    Upd --> Meta
    Upd --> Sec
    Up --> Sec
    Prof --> Sec
    Auth --> Prof
    Auth --> Sec
    Api --> Up
```

- **`src/YouTubeUpload.Core`**: メタデータモデル (`VideoMetadata`、`PlaylistMetadata`)、System.Text.Json ソース生成コンテキストと JSON Schema エクスポーター、動画/再生リスト参照のパーサー、マージ・検証ロジック、プロファイルの命名・設定・既定値ストレージ、アップロード・更新・再生リスト (`Playlists/`) のプランナーとオーケストレーター、`IYouTubeClient` と `GoogleYouTubeClient`、OAuth、セキュリティ基本部品。
- **`src/YouTubeUpload.Cli`**: System.CommandLine コマンド (`auth`、`defaults`、`upload`、`update`、`playlist`、`validate`、`schema`)、Spectre.Console のプロンプトとレンダラー、ソース生成による `--json` 出力モデル (`CliJsonModels.cs` / `CliJsonContext.cs`)、および `.NET tool` パッケージング。
- **`npm/`**: 依存関係ゼロの Node.js ランチャー (`@ytup/cli`) とパッケージング/スモークテストスクリプト。`YouTubeUpload.Cli` で生成される 6 種の自己完結型 RID バイナリを再利用します ([配布とリリース](distribution-and-release.md)を参照)。
- **`skills/`** とルートプラグインマニフェスト: 4 つの自己完結型 Agent Skills (`ytup-setup`、`ytup-prepare`、`ytup-upload`、`ytup-update`)、リファレンス、Vally の機能評価定義 (evals)、各エージェント向けマーケットプレイス/プラグインマニフェスト。
- **`website/`**: GitHub Pages にデプロイされる Astro + Starlight 製の静的ドキュメントサイト。カスタム Content Layer ローダー (`website/src/loaders/ytupDocsLoader.ts`) が `docs/` を単一の情報源として直接読み込み、相対リンク、コールアウト、連動インストール/シェルタブ、Mermaid 図、テーブルスクロールラッパーを変換します。また `sync-assets.mjs` が `/schemas/ytup.schema.json` と `/schemas/ytup-playlist.schema.json` を公開し、`starlight-llms-txt` が `/llms*.txt` を生成します。
- **`tests/YouTubeUpload.Tests`**、**`npm/tests/`**、**`tests/skills/`**、**`website/tests/`**: .NET および Node.js にまたがるオフライン自動テストスイート。

### 単一のツール識別子 (`AppName`)

ツール名 `ytup` は [`Directory.Build.props`](../../../Directory.Build.props) に `AppName` として 1 箇所だけ定義され、アセンブリメタデータ (`AppInfo`) を通じてコードへ公開されます。これにより以下が一元管理されます。

- NuGet パッケージ ID、`ToolCommandName`、CLI アセンブリ名 (`ytup.exe` / `ytup.dll`)
- `--help` の使用法行と対処ヒント (`"Run 'ytup auth login'"`) におけるコマンド名
- 設定フォルダー `~/.ytup` と環境変数プレフィックス (`YTUP_HOME`、`YTUP_CLIENT_SECRET`、`YTUP_PROFILE`)
- スキーマファイル名 (`ytup.schema.json`、`ytup-playlist.schema.json`)、Windows DPAPI のエントロピー、API クライアントのアプリケーション名

2026年12月時点で `ytup` は NuGet、PyPI、crates.io、Homebrew で取得可能でしたが、npm ではサーバー側の類似名フィルターによりスコープなしの `ytup` がブロックされるため、npm パッケージは `@ytup/cli` として公開しつつ `ytup` コマンドを提供しています。`AppName` を変更すると設定フォルダーの場所と DPAPI エントロピーが変わるため、既存のサインインと保存済み進捗が読み取れなくなります。

### メタデータモデル、スキーマ、サンプルフィクスチャ

- `VideoMetadata` と `PlaylistMetadata` は System.Text.Json ソース生成でデシリアライズされる C# レコードです。それぞれの JSON Schema は同じレコードから `System.Text.Json.Schema.JsonSchemaExporter` で生成され、説明と YouTube の制限情報を注釈したうえで [`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) および [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json) にコミットされています。いずれかのコミット済みファイルがモデルと乖離すると `SchemaTests` が失敗します。
- [`samples/video.json`](../../../samples/video.json) はローカルでのアップロードドライランに使える完全なサンプルフィクスチャです (10 秒のテスト動画、`description.md`、`description-ko.md`、韓国語ローカライズ、1280×720 サムネイル、英語・韓国語の字幕、期限切れにならないよう予約公開なし)。また、[`samples/playlist.json`](../../../samples/playlist.json) は英語・韓国語の説明文ファイルを再利用した、再生リスト用のローカルドライランフィクスチャです。動画は ffmpeg の `testsrc2` パターンと 440 Hz トーンで生成されています。

  ```bash
  ffmpeg \
    -f lavfi -i testsrc2=size=1280x720:rate=30 \
    -f lavfi -i sine=frequency=440:sample_rate=48000 \
    -t 10 \
    -c:v libx264 -pix_fmt yuv420p \
    -c:a aac -b:a 128k \
    -movflags +faststart \
    video.mp4
  ```

## アップロードフロー

```mermaid
flowchart LR
    A["検証"] --> B["サマリー + 確認"]
    B --> C["スコープ認可"]
    C --> D["private でアップロード<br/>再開可能"]
    D --> E["サムネイル"]
    E --> F["字幕"]
    F --> G["再生リスト"]
    G --> H{"公開"}
    H -->|"public/unlisted"| I["videos.update 公開設定"]
    H -->|"予約公開"| J["videos.update private + publishAt"]
    H -->|"private"| K["変更なし"]
```

1. **検証**: マージ済みメタデータをローカルで検証します ([YouTube API の制限とクォータ](../reference/limits-and-quota.md)を参照)。
2. **計画**: 保存済み進捗と照合して残りステップ、必要な OAuth スコープ、クォータコストを計算し、サマリーを表示して確認を求めます (`--yes` で省略可能、非対話実行時に `--yes` がない場合はアップロードを拒否)。
3. **アップロード**: `videos.insert` を使い、8 MB チャンク (チャンクあたり 10 分タイムアウト) の再開可能アップロードとして常に `privacyStatus: private` で送信します。既定では `part=snippet,status`、`localizations` が空でない場合は `part=snippet,status,localizations` を送信し、追加 API 呼び出しは発生しません。
4. **サムネイル**: `thumbnails.set` で設定します。
5. **字幕**: トラックごとに `captions.insert` を実行します。
6. **再生リスト**: `playlistItems.insert` で追加します。
7. **公開**: `public` または `unlisted` の場合は `videos.list` で現在のステータスを取得してから新しい公開設定で `videos.update` を呼び出します。予約公開の場合は `private` と `publishAt` を送信します (タイムスタンプが引き続き未来であることも再検証します)。`private` の場合は何も送信しません。
8. 視聴 URL と YouTube Studio の URL を表示します (`--json` 指定時は JSON を出力)。

途中で失敗した場合は公開ステップの手前で停止するため、動画は非公開のまま保たれます。

### ステータスフィールドの保持

`videos.update` は `status` パート全体を置き換え、省略された変更可能フィールドをリセットします。そのため、公開ステップでは `videos.list` からすべての変更可能フィールド (`embeddable`、`license`、`publicStatsViewable`、`selfDeclaredMadeForKids`、`containsSyntheticMedia`) をコピーし、ユーザーが指定した項目のみを上書きします。`videos.insert` では指定されたフィールドのみを送信し、未指定のブール値は含めません。`madeForKids` は読み取り専用のため送信しません。また Google クライアントライブラリは `+09` などのオフセットをそのままシリアライズするため、`publishAt` は UTC RFC 3339 形式 (`2028-01-15T00:00:00Z`) でフォーマットしています。

### 再開状態とプロファイル別分離

再開可能アップロードのセッション URI はベアラートークン相当の権限を持つため、進捗は動画ファイルの隣ではなく各ステップ完了ごとに `~/.ytup` 配下に保存されます。状態ファイルには OAuth トークンと同じ保護が適用されます ([トークンと状態の保存](security.md#トークンと状態の保存)を参照)。

- `default` プロファイルは `~/.ytup/state/` と正規化パス・サイズ・最終更新時刻の組 (`(canonical path, size, last-write time)`) による従来 SHA-256 キーを維持するため、プロファイル導入前の状態も移行なしで再開できます。
- 他のプロファイルは `~/.ytup/profiles/<name>/state/` に保存し、キーに正規化プロファイル名を混ぜることで、同じ動画ファイルを複数チャンネルへ独立してアップロードできます。
- 動画ファイルを編集するとキーが変わり、新規アップロードとして扱われます。
- 中断されたアップロードは保存済みセッション URI から再開します (セッションが期限切れの場合は新規アップロードを開始)。完了済みステップはスキップされ、サムネイルはファイル変更時に再実行、字幕トラックは `(language, name)` で識別、公開ステップは対象公開設定や予約時刻が変わった場合に再実行されます。
- `--restart` は保存済み進捗を無視し、実際のアップロード開始直前にのみ削除するため、`--restart --dry-run` や確認拒否時は進捗が保持されます。
- `UploadState` にはフィールド別ハッシュ (`title`、`description`、`tags`、`localizations`)、適用済みの `category`、`language`、ステータスフラグ、字幕ファイルのフィンガープリント (`AppliedMetadataState`) が記録されます。これらの項目を編集してから `ytup upload` を再実行すると警告が出て、そのまま実行できる `ytup update` コマンドが表示されます (ハッシュ記録がない旧状態ファイルでは誤警告を出しません)。

## 更新フロー

`ytup update` は 5 段階の読み取り・マージ・書き込みパイプラインでアップロード済み動画を編集します。

1. **対象解決**: `--video-id` (11 文字の動画 ID または対応 YouTube URL)、`--video <file>` (保存済み `UploadState` 経由)、`--meta` の `video` フィールド (`--video-id` 指定時は無視)、または対話プロンプトから動画 ID を解決します。
2. **優先順位**: **CLI オプション > `--meta` JSON > YouTube の現在値** (編集フラグなしの対話モードでは **対話的なフィールド選択 > YouTube の現在値**)。単一フィールド編集で既存の動画メタデータを上書きしないよう、プロファイルのアップロード既定値 (`ytup defaults`) は意図的に適用しません。
3. **フェーズ 1 — 読み取り (最小権限)**: `youtube.readonly` (`youtube.force-ssl` でも充足) で接続し、`videos.list(part=snippet,status,localizations)` を呼び出します。動画のチャンネルがアクティブプロファイルのキャッシュ済みチャンネルと異なる場合は `channelMismatch` 警告を出します。対話モードで編集フラグがない場合は現在値を表示し、現在値を選択済みにした Spectre の `MultiSelectionPrompt` (`PromptAsync`) を起動します。`captions.list` (`youtube.force-ssl`) と `playlistItems.list` (`youtube.readonly`) は最終パッチで必要な場合のみ遅延実行されます。
4. **マージと差分計算**:
   - **`snippet`**: YouTube が `defaultAudioLanguage` を `en-US` にリセットしないよう、`title`、`categoryId`、`description`、`tags`、`defaultLanguage`、`defaultAudioLanguage` を保持します。`--clear-description`/`--clear-tags` (または `--meta` の `""`/`[]`) で任意フィールドをクリアします。
   - **`status`**: 変更可能フィールドを保持し、強制非公開動画やメンバー限定動画で `403 forbiddenPrivacySetting` が起きないよう常に現在の `privacyStatus` を送信します。`--publish-at` なしで `--privacy` を指定すると既存の予約公開がキャンセルされます。
   - **`localizations`**: 大文字・小文字を区別せず言語単位でマージします。最後の非既定言語ローカライズを削除する際は、空マップ `{}` が YouTube に無視されるため既定言語エントリのみを含むマップを送信します。
   - **最小パート送信**: 変更のあるパートのみを 1 回の `videos.update` 呼び出し (50 ユニット) で送信します。差分がなければ何も書かずに終了します (`isNoOp: true`)。
   - **サムネイル、字幕、再生リスト**: 保存済み状態のフィンガープリントと一致する `--meta` のサムネイル/字幕は自動スキップします (CLI フラグまたは `--force-thumbnail` で上書き可能)。字幕は一致する非 ASR トラックを `captions.update` (上限 20 MiB を検証) で置換するか、`captions.insert` で新規追加します。再生リスト追加は `playlistItems.list` で重複排除し、`--remove-playlist` は一致アイテムを削除します。
5. **サマリー、`--dry-run`、確認、フェーズ 2 — 書き込み**: 変更前後の差分、読み取り＋書き込みクォータ見積もり、権限状態を表示します。`--dry-run` は書き込み前で終了します。書き込み適用前に、読み取りクライアントより広いスコープが必要な場合のみスコープを昇格し (サムネイルのみなら `youtube.upload`、メタデータ・字幕・再生リストなら `youtube.force-ssl`)、完了後に該当するローカル `UploadState` を同期します。

## プロファイル、プロンプト、キャンセル処理

### プロファイル保存モデル

- プロファイル名は大文字・小文字を区別せず照合し、表示時の大文字・小文字を保持するケバブケース (`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`、最大 64 文字、OS 予約デバイス名は拒否) を採用しています。保存パス、トークンキー、アップロード状態キーには小文字の正規化キーを使い、`profile.json` に入力時の表示用ケースを保存します (`default` は常に小文字)。
- アクティブプロファイルは `~/.ytup/config.json` に、プロファイル別のキャッシュ済み ID 情報 (`accountEmail`、`channelId`、`channelTitle`、`channelHandle`) とアップロード既定値は `~/.ytup/profiles/<name>/profile.json` に保存されます。読み取り操作はディレクトリもファイルも作成しないため、`--dry-run` や `auth status` の書き込みゼロ保証が保たれます。

### 説明文エディターのセキュリティと待機動作

対話型の説明文エディターは `$VISUAL`、`$EDITOR`、Windows のメモ帳 (その他 OS では `nano`、次いで `vi`) の順で解決します。一時ファイルはユーザーの一時ディレクトリに作成され、終了後に削除されます。ローカルバイナリのハイジャック (プロジェクトディレクトリに仕込まれた `cmd.exe` や `notepad.exe` など) を防ぐため、メモ帳と `cmd.exe` は `NoDefaultCurrentDirectoryInExePath` を設定した絶対システムパスから起動し、`nano`/`vi` は絶対パスの `PATH` エントリからのみ解決します。エディターが 2 秒以内に終了した場合 (`--wait` なしの VS Code やタブ形式のメモ帳など)、ファイルを読み込む前に Enter キーを待ちます。

### キャンセル処理 (`ConsoleCancellation`)

Ctrl+C および SIGTERM は共有の `CancellationToken` を通じてプロンプト、エディター待機、ブラウザーサインイン待機、API 呼び出しをキャンセルし、端末カーソルを復元して終了コード `130` で静かに終了します (アップロード開始済みの場合は再開ヒントを表示)。500 ms 以内の 2 回目の Ctrl+C はデバウンスされ、それ以降の押下では即座に終了します。

- `ConsoleCancellation` は `PosixSignalRegistration` を使用します。コマンド実行中の 2 回目のシグナルで未処理例外が発生するのを防ぐため、System.CommandLine 組み込みの終了ハンドラーは無効化しています (`ProcessTerminationTimeout = null`)。
- 同期の `Prompt` はスレッドをブロックしてキャンセルできないため、すべての対話プロンプトで Spectre.Console の `PromptAsync(prompt, cancellationToken)` を使用しています。
- Windows では、`code.cmd` などのバッチラッパーエディターで Ctrl+C 押下時に `cmd.exe` の `"Terminate batch job (Y/N)?"` が出ないよう、説明文エディターを独立したプロセスグループで起動します。

## 機械可読な `--json` と対象コマンド限定の `--dry-run`

- **対象コマンド限定の `--dry-run`**: ファイル、状態、または YouTube への変更をプレビューする変更系コマンド (`upload`、`update`、`auth init`、`auth logout`、`auth remove`、`defaults set`、`defaults clear`) にのみ付与し、読み取り専用コマンド (`auth status`、`auth list`、`defaults show`、`validate`、`schema`)、`auth login`、`auth switch` からは除外しています。非破壊のコア検査ヘルパー (`PrivateFile.PreviewRemoveGroupAndOtherAccess`、`ClientSecretsInstaller.InspectPermissions`、`ClientSecretsInstaller.PreviewInvalidatedSignIns`、`ProfileStore.PreviewDeleteProfile`、`ProtectedTokenDataStore.CountAll`/`CountOrphans`) により、ドライランと本番変更で同一ロジックを共有しつつ `~/.ytup` への書き込みも Google への通信も行わないことを保証しています。
- **機械可読な `--json`**: `schema` を除くすべてのコマンドが対応しています。型付き DTO レコード (`src/YouTubeUpload.Cli/Json/CliJsonModels.cs`) をソース生成の `CliJsonContext` (camelCase、`WhenWritingNull`、インデント付き) で生の `CliEnvironment.Output` (stdout) に直接シリアライズするため、Spectre のテーブル、プロンプト、プログレスバーが stdout に混入しません。パース失敗や例外時には正確な終了コード (`0`、`1`、`2`、`3`、`130`) を保ったままマスク済みの `CliJsonErrorResponse` エンベロープ (`command`、`ok: false`、`exitCode`、`error`、任意の `hint`/`videoId`/`step`/`issues`) を出力します。シークレットやトークンはどの JSON DTO にも含まれません。

## テスト

すべての自動テストはフェイク実装に対して完全オフラインで実行され、サインインや YouTube への通信は一切行いません。

- **`.NET` (`dotnet test`、`global.json` 経由の Microsoft.Testing.Platform 上の xUnit v3)**: JSON パースと相対パス解決、マージ優先順位、すべての検証ルール、スキーマ乖離 (`SchemaTests`)、スコープ計画と充足判定、フェイク `IYouTubeClient` に対する `UploadOrchestrator` と `UpdateOrchestrator` のステップ順序・差分・再開・ステータス保持、保護トークンストア、プロファイル命名と大文字・小文字保持解決、プロファイル別のトークン/状態/クライアント分離、キャッシュ済み ID 情報、`ytup defaults`、`auth init` の権限強化と選択的トークン無効化、`InputFileGuard` (末尾ドット/スペース、8.3 短縮名、ジャンクション、シンボリックリンク、ハードリンク、プロファイルファイル)、OAuth の `state` 検証と PKCE 形式、シークレットマスク処理、パッケージ README とアイコン検査 (`PackageReadmeTests`、`PackageIconTests`、`NpmPackageTests`)、さらに `auth`、`defaults`、`upload`、`update`、`--json`、対象限定 `--dry-run`、ガイドプロンプト、終了コード、キャンセル処理を含むエンドツーエンド CLI 実行をカバーしています。
- **npm ランチャー (`node --test "npm/tests/*.test.mjs"`)**: プラットフォーム/libc 解決、任意依存関係欠如時の診断メッセージ、終了コード転送、シグナル処理をカバーしています。
- **AI エージェントスキル (`node --test "tests/skills/*.test.mjs"` + Vally)**: 各エージェント向けマニフェスト整合性、バージョン同期 (`sync-skill-versions.mjs`)、厳格な 1024×1024 PNG チャンク検証、スキルごとのワークフロー/安全契約、相対リンク解決、静的な Vally 仕様・リファレンスリント (`.github/scripts/lint-skills.mjs`)、および厳格な Vally 機能評価検証 (`skills/*/evals/*/eval.yaml`) をカバーしています。
- **ドキュメントサイト (`website/`)**: `npm --prefix website test` が Markdown のリンク・コールアウト・タブ・Mermaid・テーブル変換とロケール限定フォント選択を検証し、`astro check` が TypeScript/Astro の型を検証し、`verify-build.mjs` が全生成ルート、セクションリダイレクト、ホスト版スキーマのバイト一致、`/llms*.txt` 出力、ライトテーマ専用レンダリング、フォント分離、内部見出しアンカーを検証します。

CI では Windows、macOS、Ubuntu の 3 OS で .NET と npm のテストスイートおよびパッケージ化済み NuGet/npm スモークテストを実行します。実際のブラウザーサインインと本番 YouTube アップロードは手動のエンドツーエンド確認として位置づけています。
