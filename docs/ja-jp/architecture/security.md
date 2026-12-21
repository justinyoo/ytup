# セキュリティ設計

OAuth PKCE と `state` 検証、最小権限スコープ、保護されたトークンおよび状態の保存、シークレットのマスク処理、`InputFileGuard` を含む `ytup` のセキュリティアーキテクチャです。

この設計は、`porjo/youtubeuploader` や `eat-pray-ai/yutu` など同種の YouTube アップロード CLI のレビューで指摘されたセキュリティ課題に明確に対処しています。

## OAuth

- **PKCE とオフライン更新**: `Google.Apis.Auth` の `PkceGoogleAuthorizationCodeFlow` を使用し、PKCE (`S256`)、`access_type=offline`、`prompt=consent` (リフレッシュトークンを確実に発行させるため)、およびインクリメンタル認可用の `include_granted_scopes=true` を有効にしています。
- **ループバック専用リダイレクト**: リテラルのリダイレクト URI `http://127.0.0.1:<port>/authorize/` にバインドします (`CallbackUriChooserStrategy.ForceLoopbackIp` を指定した `LocalServerCodeReceiver`)。Windows では `HttpListener` (`http.sys`) が `127.0.0.1` のみで待ち受けて LAN 接続を拒否することを確認済みであり、macOS と Linux でもマネージドリスナーがリテラルのループバックアドレスにバインドします。
- **明示的な `state` 検証**: `Google.Apis.Auth` のインストール済みアプリ用フローは `state` の設定も検証も行いません。`ytup` はコードレシーバーをラップし、`RandomNumberGenerator` で暗号論的に安全な 256 ビットのランダム `state` を生成して、定数時間比較で `state` が一致しないコールバックを拒否します。
- **待機時間の上限とキャンセル**: ブラウザーサインインは既定で 5 分間待機し (`--timeout` で 10～3,600 秒を指定可能)、Ctrl+C によるキャンセルに対応します。
- **デスクトップ アプリ用クライアントの強制**: Google の**デスクトップ アプリ**用 OAuth クライアント JSON のみを受け入れ、**ウェブ アプリケーション**用クライアントファイルは拒否します。
- **手動ブラウザー起動フォールバック**: ブラウザーの自動起動が利用できない場合でも手動で開けるよう、認可 URL (シークレットは含まない) を表示します。

## 最小権限

- **既定のサインイン (`ytup auth login`)**: `https://www.googleapis.com/auth/youtube.force-ssl` に加えて、OIDC アカウント識別スコープ (`openid` および `https://www.googleapis.com/auth/userinfo.email`) を要求します。この単一の YouTube スコープでアップロード、`ytup update` による編集、サムネイル設定、チャンネル情報の読み取り (`channels.list`、1 ユニット)、字幕・再生リスト管理、公開・予約公開をすべてカバーし、冗長な `youtube.readonly` チェックボックスを省いています。アカウントのメールアドレスは追加のネットワーク通信なしで `id_token` からローカルに抽出します。
- **任意の狭域スコープ (`ytup auth login --upload-only`)**: `https://www.googleapis.com/auth/youtube.upload` と読み取り専用のアカウント・チャンネル識別スコープ (`https://www.googleapis.com/auth/youtube.readonly`、`openid`、`email`) のみを要求します。非公開アップロード、カスタムサムネイル、字幕検査なしの `update --dry-run` に対応します。
- **ステップ単位のスコープ追跡**: `upload` と `update` はステップごとに正確なスコープを追跡し (読み取りは `youtube.readonly`、`videos.insert` と `thumbnails.set` は `youtube.upload`、`videos.update`・字幕・再生リストは `youtube.force-ssl`)、`youtube.force-ssl` は `youtube.upload` と `youtube.readonly` の両方を満たすものとして扱います。狭域の `--upload-only` や従来の `youtube.upload` トークンも非公開アップロードで引き続き動作し、より広い権限が必要なステップに到達した場合のみインクリメンタルに昇格します。
- **広範なスコープは一切要求しない**: `ytup` は `youtube` や `youtubepartner` を決して要求しません。
- **同意チェックボックスの検証**: Google の同意画面ではユーザーが個別のスコープのチェックを外せるため、サインイン後に付与されたスコープを検証し、必須スコープが欠けている場合は明確にエラーとします (任意の識別スコープは警告付きでグレースフルに縮退します)。
- **非対話実行時の安全性**: `--no-input` モード (または TTY がない環境) ではブラウザーを一切開かず、終了コード `3` で失敗します。

## トークンと状態の保存

- **クロスプラットフォーム共通の設定フォルダー**: OS ごとに異なる `%APPDATA%`/`XDG_CONFIG_HOME` ではなく、すべてのファイルを `~/.ytup` (Windows では `%USERPROFILE%/.ytup`、macOS と Linux では `$HOME/.ytup`) に集約し、ドキュメントやスクリプトを一貫させています。絶対パスの `YTUP_HOME` で変更可能です。
- **保護されたトークン**: カスタム `IDataStore` 経由で `tokens/` 配下に保存し、正規化されたプロファイル名をキーとします (プロファイル導入前のサインインは移行なしで `default`)。Windows では DPAPI (`CurrentUser`、`AppName` 由来のエントロピー付き) で暗号化し、macOS と Linux では `0700` ディレクトリ内に権限 `0600` でアトミック書き込み (一時ファイル作成＋リネーム) します。カレントディレクトリには一切書き込まず、Google 既定の `FileDataStore` も使用しません。
- **プロファイル設定と既定値**: `~/.ytup/config.json` (アクティブプロファイル) と `~/.ytup/profiles/<name>/profile.json` (キャッシュ済み ID 情報とアップロード既定値) は、Unix では `0700` ディレクトリ内に権限 `0600` でアトミック書き込みされます。読み取り処理はファイルもディレクトリも作成しません。
- **OAuth クライアントファイル (`client_secret.json`)**:
  - 共有の既定パス: `~/.ytup/client_secret.json`。任意のプロファイル別上書き: `~/.ytup/profiles/<name>/client_secret.json`。
  - 解決優先順位: `--client-secret` > `YTUP_CLIENT_SECRET` > プロファイル別ファイル > 共有ファイル。
  - `ytup auth init` はダウンロードした JSON を 1 回だけ読み込み (上限 64 KB)、デスクトップ アプリ用クライアントであることを検証してアトミック書き込み (`0600` の一時ファイル＋リネーム) し、`--keep` がない限り元ファイルを削除します。ファイル引数を省略した場合は、ダウンロードフォルダー (Windows の Downloads 既知フォルダー、`XDG_DOWNLOAD_DIR`、または `~/Downloads`) にある最新の `client_secret*.json` を提案します。
  - クライアントファイル自体はプレーン JSON のままです (Google のライブラリが要求するため。デスクトップ アプリのクライアントシークレットは機密値ではありません)。Windows ではユーザープロファイルの ACL に依存し、macOS と Linux では `auth init` がファイル、プロファイルディレクトリ、`~/.ytup` からグループ/その他のアクセス権を削除します。カスタムの `YTUP_HOME` に対しては、`auth init` は中身が `ytup` 自身のエントリ (`client_secret.json`、`config.json`、`profiles`、`tokens`、`state`、`.DS_Store`) のみで構成されている場合に限ってディレクトリ権限を強化し、それ以外のファイルがある場合は警告を出して共有ディレクトリを意図せず chmod しないようにしています。
  - 異なるクライアント ID のファイルで既存クライアントを置き換える場合は確認または `--force` を求め、そのクライアントに紐づくローカルサインインのみを削除します (独立したプロファイル別クライアントを持つ他プロファイルのトークンは保持)。同じクライアント ID のシークレット更新では既存サインインを維持します。
  - 解決されたクライアントシークレットファイルやそのインストール先ディレクトリをグループや他ユーザーが読み取れる場合、`ytup auth status` が警告を出します。
- **移動可能なフォルダー**: DPAPI エントロピーは `AppName` から導出され、ファイル名にもフォルダーパスを埋め込まないため、`YTUP_HOME` で `~/.ytup` を別の場所へ移動しても、同じマシン・同一ユーザーアカウント上であればサインインと保存済み進捗を引き続き読み取れます。

## 出力にシークレットを含めない

- `--verbose` を指定した場合であっても、トークン、認可コード、クライアントシークレットが表示、ログ出力、または `--json` シリアライズされることはありません。
- Google クライアントライブラリのロガーは既定の `NullLogger` のまま維持しています (デバッグレベルでの認可コード出力やエラーレベルでの再開可能アップロードセッション URI ダンプを防ぐため)。HTTP リクエスト/レスポンスボディも一切ダンプしません。
- `client_secret.json` やトークンストアのパースエラーでは、シークレット値を含み得るパーサー詳細をそのまま出力せず汎用メッセージを返します。
- ターミナル出力と `--json` エラーエンベロープの両方のエラー出力はすべて `SecretRedactor` を通過させ、多層防御としてアクセストークン、リフレッシュトークン、認可コード、クライアントシークレットに類似する値をマスクします。

## 入力ファイル

ユーザーが指定するすべての入力ファイル (動画、サムネイル、字幕、説明文ファイル、メタデータ JSON) は `InputFileGuard` を通じて開かれます。

- **拡張子許可リスト**: 拒否リストではなく種別ごとの許可リストを用い、ユーザー指定パスと解決後の最終パスの両方でチェックします。
- **オープン済みハンドルの実体検証**: ファイルを開いた後、`InputFileGuard` は**実際に開かれたファイル**を特定します。Windows では `GetFinalPathNameByHandleW` に加えてボリュームシリアル番号と 128 ビットファイル ID (`FileIdInfo` を用いた `GetFileInformationByHandleEx`、ReFS や Dev Drive にも対応)、Linux では `/proc/self/fd`、macOS およびその他の Unix ではシンボリックリンク解決を使用します。
- **設定フォルダーの除外**: 有効な `client_secret.json` または `~/.ytup` 配下の任意のファイル (`config.json`、`profiles/`、`tokens/`、`state/`) に解決されるファイルはすべて拒否します。オープン済みハンドルを検査することで、末尾のドットやスペース、Windows の 8.3 短縮名 (`YOUTUB~1.JSO`)、シンボリックリンク、ディレクトリジャンクション、および (Windows での) ハードリンクによる回避を防ぎます。
- **TOCTOU 緩和とマジックバイト検査**: アップロードは同じオープン済みハンドルから読み込み (読み取り共有のみ)、サムネイルには有効な JPEG または PNG のファイル署名を必須とし、検証後に動画のサイズや最終更新時刻が変化していた場合はアップロードステップを中断します。
