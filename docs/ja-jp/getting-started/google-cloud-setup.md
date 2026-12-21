# Google Cloud のセットアップ

`ytup` は、ユーザー自身の Google OAuth クライアントを経由して YouTube チャンネルへ動画をアップロード・更新します。これは初回のみのセットアップで、数分で完了します。

*Google Cloud コンソールの手順最終確認日: 2026年12月14日*

## OAuth クライアントを作成する

1. [Google Cloud コンソール](https://console.cloud.google.com/)でプロジェクトを作成するか、既存のプロジェクトを選択します。課金設定は不要です。
2. [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com)のページを開き、上部に目的のプロジェクトが選択されていることを確認して **有効にする (Enable)** を選択します。
3. OAuth 同意画面である[Google Auth Platform](https://console.cloud.google.com/auth/overview)を開き、**開始 (Get started)** を選択してアプリを作成します。
   - **アプリ情報 (App information)**: `ytup` などのアプリ名と、ユーザーサポートメールに自分のメールアドレスを入力します。
   - **対象 (Audience)**: **外部 (External)** を選択します。
   - **連絡先情報 (Contact information)**: 自分のメールアドレスを入力します。

   Google API サービスのユーザーデータポリシーに同意し、**作成 (Create)** を選択します。**データアクセス (Data access)** ページでスコープを追加する必要はありません (`ytup` はサインイン時に必要なスコープのみを要求します)。
4. [対象 (Audience)](https://console.cloud.google.com/auth/audience) ページで公開ステータスを**テスト (Testing)** のまま維持し、**アプリを公開 (Publish app)** は選択しないでください。**テスト ユーザー (Test users)** で **Add users** を選択し、チャンネルを所有する Google アカウント (およびプロファイルとして使いたい他の Google アカウント) を追加します。
5. [クライアント (Clients)](https://console.cloud.google.com/auth/clients) ページで **クライアントを作成 (Create client)** を選択し、アプリケーションの種類として **デスクトップ アプリ (Desktop app)** を選び、名前を入力して **作成 (Create)** を選択します。

   **表示されるダイアログで「JSON をダウンロード (Download JSON)」を選択してください。** Google がクライアントシークレットを表示するのは作成時の 1 回限りであり、後からダウンロードし直すことはできません。ダイアログを閉じてしまった場合は、そのクライアントを削除して新しく作成してください。

> **注：** ステータスを**テスト (Testing)** のままにしておくと、サインインできるユーザーを登録済みテスト ユーザーに制限でき、機密性の高い YouTube スコープ (`youtube.upload`、`youtube.readonly`、`youtube.force-ssl`) に対する Google の OAuth 審査を回避できます。テスト状態の外部アプリでは Google によりリフレッシュトークンが **7 日間**で失効します (案内が出たら `ytup auth login` を再実行してください)。7 日ごとの失効を避けるには、対象を**内部 (Internal)** にする (Google Workspace アカウントのみ)、または審査なしで**アプリを公開 (Publish app)** する (100 ユーザー未満) 方法があります。公開すると 7 日ごとの失効はなくなりますが、クライアントファイルを持つ任意の Google アカウントがサインインを試行可能になり、未確認アプリの警告は引き続き表示されます。

## クライアントシークレットをインストールする

ダウンロードした JSON ファイルを `ytup auth init` でインストールします。

```bash
ytup auth init
```

`ytup` はダウンロードフォルダーから最新の `client_secret*.json` を見つけて確認を求めます。ファイルが**デスクトップ アプリ**用クライアントのものであることを検証し、`~/.ytup/client_secret.json` (Windows では `%USERPROFILE%/.ytup/client_secret.json`) として保存したうえで、元のダウンロードファイルを削除します。macOS と Linux では、ファイルとフォルダーのアクセス権限が所有者のみ読み取り可能 (`0600` および `0700`) に設定されます。

- **特定のファイルをインストールする**: `ytup auth init path/to/client_secret.json` のようにパスを指定します。元のファイルを残す場合は `--keep` を、変更内容を事前確認する場合は `--dry-run` を付けます。
- **手動コピーしたファイルの権限を修正する**: ファイル引数を省略して `ytup auth init` を実行します。他のユーザーが読み取れる状態になっている場合、`ytup auth status` が警告を表示します。
- **カスタムパスを使う**: クライアントファイルを別の場所に置くには `--client-secret <path>` を指定するか `YTUP_CLIENT_SECRET` を設定します。設定フォルダー全体を移動するには、`YTUP_HOME` に絶対パスを設定します。
- **既存クライアントを置き換える**: 異なるクライアント ID のファイルをインストールすると確認を求められ (`--force` で省略可能)、新しいクライアントでは更新できなくなる影響対象のローカルサインインが削除されます。同じクライアント ID でシークレットのみをローテーションする場合は、既存のサインインが維持されます。

## サインインする

サインインし、接続された Google アカウントと YouTube チャンネルを確認します。

```bash
ytup auth login
ytup auth status
```

- `--profile` を指定せずに初めてサインインすると、プロファイル名 (既定値: `default`) の入力を求められ、そのプロファイルがアクティブになります。
- ブラウザーで Google のサインイン画面が開きます (ブラウザーが開かない場合は、手動で開けるよう URL が表示されます)。Google から未確認アプリの警告が表示されますが、テスト状態の自作アプリでは想定どおりの動作なので **続行 (Continue)** を選択してください。
- Google アカウントで複数のチャンネル (ブランド アカウントなど) を管理している場合、どのチャンネルを認可するか尋ねられるため、このプロファイルに紐づけるチャンネルを選択します。
- 既定では、`ytup` は `youtube.force-ssl` (*YouTube 動画、評価、コメント、字幕の参照、編集、完全な削除*) に加えて `openid` と `email` を要求します。これにより、アップロード、`ytup update`、サムネイル、チャンネル表示、字幕、再生リスト、公開・予約公開のすべてに対応します。
- 権限を非公開アップロードとサムネイル設定 (および字幕なしの読み取り専用 `update --dry-run`) に制限したい場合は、`ytup auth login --upload-only` を実行します。この場合、`youtube.upload`、`youtube.readonly`、`openid`、`email` のみが要求されます。同意画面のチェックボックスはすべてオンのままにしてください。
- `ytup auth status` で設定を確認します。**OAuth client** に `Desktop app client`、**Signed in** に `yes`、**Account** と **Channel** にサインイン済みのアカウントとチャンネルが表示されます。

## 複数のアカウントとチャンネル

既定では、1 つの Google Cloud プロジェクトと共有の `~/.ytup/client_secret.json` をすべてのプロファイルで共用できます。

1. [対象 (Audience)](https://console.cloud.google.com/auth/audience) ページの**テスト ユーザー (Test users)** に追加の Google アカウントを登録します (追加チャンネルが登録済み Google アカウント配下のブランド アカウントである場合は、この手順は不要です)。
2. ケバブケースのプロファイル名を指定してサインインし、Google の同意画面で該当チャンネルを選択します。

   ```bash
   ytup auth login --profile work --switch
   ytup auth list
   ```

命名ルール、プロファイルの切り替え、プロファイル別アップロード既定値については、[プロファイルとアップロード既定値](../guides/profiles-and-defaults.md)を参照してください。

### プロファイル別の OAuth クライアント (任意)

YouTube Data API のクォータは Google Cloud プロジェクト単位で管理されます (既定は 1 日あたり 10,000 ユニット + `videos.insert` 100 回/日)。特定のプロファイルに専用の Google Cloud プロジェクトやクォータを割り当てたい場合は、そのプロジェクトのデスクトップ アプリ用 OAuth JSON をダウンロードし、対象プロファイル専用としてインストールします。

```bash
ytup auth init path/to/work_client_secret.json --profile work
ytup auth login --profile work
```

`ytup` はこのファイルを `~/.ytup/profiles/work/client_secret.json` (macOS と Linux では `0600`) に保存し、`work` プロファイルでのみ使用します。他のプロファイルは引き続き共有の `~/.ytup/client_secret.json` を使用します。共有クライアントを置き換えた場合は共有クライアントを使っているプロファイルのローカルサインインのみが削除され、プロファイル専用クライアントを置き換えた場合はそのプロファイルのローカルサインインのみが削除されます。

## 別のコンピューターで ytup を使う

別のコンピューターには `client_secret.json` (およびプロファイル別の `profiles/<name>/client_secret.json` がある場合はそれら) のみをコピーし、`ytup auth init <file>` (または `--profile <name>`) でインストールしてから `ytup auth login` を実行してください。`tokens` フォルダーはコピーしないでください。コンピューターごとに個別のサインインが必要であり、Windows ではトークンを作成したコンピューター上の本人アカウントでしか復号できません。

## トラブルシューティング

<details>
<summary>サインイン時にアクセスがブロックされる (アカウントがテスト ユーザーではない)</summary>

外部アプリが**テスト (Testing)** 状態の間は、登録済みのテスト ユーザーのみがサインインできます。[対象 (Audience)](https://console.cloud.google.com/auth/audience) ページを開き、チャンネルを所有する Google アカウントを**テスト ユーザー (Test users)** に追加してから、`ytup auth login` を再実行してください。

</details>

<details>
<summary>7 日後にサインインが期限切れになる (<code>invalid_grant</code>)</summary>

外部アプリが**テスト (Testing)** 状態の間は、Google によりリフレッシュトークンが 7 日間で失効します。`ytup auth login` (必要に応じて `--profile <name>` や `--upload-only` を付与) を実行して再サインインしてください。

</details>

<details>
<summary>「このアプリは Google で確認されていません」という警告が表示される</summary>

**テスト (Testing)** 状態の自作 OAuth アプリでは想定どおりの警告です。**続行 (Continue)** を選択してサインインを進めてください。

</details>

<details>
<summary>サインイン後に権限不足が報告される</summary>

Google の同意画面では個別の権限チェックを外せます。権限が付与されていない旨のエラーが出た場合は、再度 `ytup auth login` を実行し、要求されたチェックボックスをすべてオンにしたまま進めてください。

</details>

<details>
<summary>ウェブ アプリケーション用クライアントが拒否される</summary>

`ytup` は**デスクトップ アプリ (Desktop app)** 用クライアントを必要とし、**ウェブ アプリケーション (Web application)** のファイルは拒否します。[クライアント (Clients)](https://console.cloud.google.com/auth/clients) ページでデスクトップ アプリ用クライアントを作成し、その JSON を `ytup auth init <file>` でインストールしてください。

</details>

<details>
<summary>「JSON をダウンロード」をクリックする前にダイアログを閉じてしまった</summary>

Google がクライアントシークレットを表示するのは 1 回限りです。[クライアント (Clients)](https://console.cloud.google.com/auth/clients) ページで該当クライアントを削除し、新しい**デスクトップ アプリ**用クライアントを作成して、表示されるダイアログで **JSON をダウンロード (Download JSON)** を選択してください。

</details>

<details>
<summary>他のユーザーが <code>client_secret.json</code> を読み取れるという警告が出る (macOS および Linux)</summary>

ファイル引数を指定せずに `ytup auth init` (プロファイル別クライアントの場合は `ytup auth init --profile <name>`) を実行してインストール済みファイルとフォルダーの権限を修正するか、`--client-secret` や `YTUP_CLIENT_SECRET` で別の場所に置いている場合は `chmod 600 <path>` を実行してください。

</details>

<details>
<summary><code>ytup auth switch</code> を実行したのに別のプロファイルが使われる</summary>

シェルの `YTUP_PROFILE` 環境変数は、`config.json` に保存されたアクティブプロファイルより優先されます。`ytup auth list` または `ytup auth status` で環境変数による上書きがないか確認し、`YTUP_PROFILE` を解除または更新してください。

</details>

<details>
<summary>インストールした <code>client_secret.json</code> が無視される</summary>

シェルの `YTUP_CLIENT_SECRET` 環境変数は、プロファイル別および共有のインストール済みクライアントファイルより優先されます。`ytup auth status` で実際に参照されているファイルを確認し、インストール済みファイルを使いたい場合は `YTUP_CLIENT_SECRET` を解除してください。

</details>

## アクセス権の取り消し

単一プロファイルのサインアウトからローカルの `ytup` 状態の完全削除まで、目的に応じたクリーンアップレベルを選択できます。

| 対象範囲 | 操作 | 削除されるもの | 保持されるもの |
| --- | --- | --- | --- |
| アクティブまたは指定プロファイル | `ytup auth logout [--profile <name>]` | Google の OAuth 認可 + プロファイルのトークン | アップロード既定値、進捗、OAuth クライアント |
| サインイン済みの全プロファイル | `ytup auth logout --all` | Google の認可 + 全プロファイルのトークン | アップロード既定値、進捗、OAuth クライアント |
| プロファイルの完全削除 | `ytup auth remove --profile <name>` | 認可、トークン、既定値、進捗、プロファイル別クライアント | 他のプロファイル、共有 OAuth クライアント |
| Google アカウント側での取り消し | [myaccount.google.com/connections](https://myaccount.google.com/connections) | Google 側のアプリ認可 | ローカルの `~/.ytup` ファイル |
| ローカルの完全リセット | `~/.ytup` (Windows では `%USERPROFILE%/.ytup`) を削除 | ローカルの全トークン、プロファイル、既定値、クライアントファイル | アップロード済みの YouTube 動画 |

```bash
# アクティブプロファイルをサインアウトする (名前付きプロファイルの指定も可能)
ytup auth logout
ytup auth logout --profile work

# サインイン済みのすべてのプロファイルを一括サインアウトする
ytup auth logout --all

# プロファイルとそのローカルフォルダーを完全に削除する
ytup auth remove --profile work
```

`logout` や `remove` に `--dry-run` を付けると変更を行わずに内容をプレビューできます。また、`auth logout` や `auth remove` に `--no-revoke` を付けると Google に接続せずにローカルファイルのみを削除します。

> **注意：** `~/.ytup` (Windows では `%USERPROFILE%/.ytup`) を削除すると、ローカルの全トークン、プロファイル、アップロード既定値、保存された再開進捗、インストール済み `client_secret.json` ファイルが完全に失われます。先にローカルのトークンを削除した場合に Google 側の OAuth 認可も取り消すには、[myaccount.google.com/connections](https://myaccount.google.com/connections) からアプリを削除してください。
