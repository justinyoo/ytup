# クイックスタート

サインインなしでアップロード計画をローカルプレビューし、自分の Google OAuth クライアントを接続して、ターミナルから最初の YouTube 動画をアップロードまたは編集する手順です。

## 1. `ytup` をインストールする

npm (Node.js 22 以上、.NET ランタイム不要) または .NET グローバルツール (.NET 10 SDK 以上) のいずれかを選びます。

<!-- tabs:install -->
<!-- tab:npm -->
```bash
npm install --global @ytup/cli
```
<!-- tab:.NET -->
```bash
dotnet tool install --global ytup
```
<!-- /tabs -->

その他のインストール方法、プラットフォームの詳細、ソースからのビルド手順は[インストール](installation.md)を参照してください。

## 2. サインインせずにアップロードをプレビューする

Google Cloud プロジェクトを作成したり `~/.ytup` に何かを書き込んだりすることなく、メタデータを検証し、アップロード計画、必要な権限、クォータ見積もりを確認できます。

リポジトリのローカルクローンから試す場合:

```bash
ytup upload --meta samples/video.json --dry-run
```

手元の動画ファイルを使う場合:

```bash
ytup upload \
  --video my-video.mp4 \
  --title "My video" \
  --dry-run
```

`upload --dry-run` はすべての項目をローカルで検証し、予定ステップを表示して終了コード `0` で終了します。YouTube にも `~/.ytup` にも一切アクセスしません。

## 3. Google Cloud OAuth を一度だけセットアップする

[Google Cloud のセットアップ](google-cloud-setup.md)に従って、Google Cloud プロジェクトに**デスクトップ アプリ**用の OAuth クライアントを作成し、JSON ファイルをダウンロードします。その後、クライアントをインストールしてサインインします。

```bash
ytup auth init
ytup auth login
ytup auth status
```

`ytup auth init` はダウンロードフォルダーから最新の `client_secret*.json` を検出し、所有者のみ読み取り可能な権限で `~/.ytup/client_secret.json` にインストールして元のダウンロードファイルを削除します。`ytup auth login` はブラウザーを開き、プロファイル名 (既定値: `default`) の入力を求めてサインインします。

## 4. 最初の動画をアップロードする

動画ファイルだけを指定して `ytup upload` を実行し、対話プロンプトに答えていきます。

```bash
ytup upload --video my-video.mp4
```

`ytup` は入力内容を検証し、対象プロファイル、アカウント、チャンネル、実行ステップ、クォータのサマリーを表示して確認を求めます。動画はまず**非公開 (private)** としてアップロードされ、サムネイル、字幕、再生リストを適用した後に最終的な公開設定または公開予約が反映されます。途中で失敗しても動画は非公開のまま保たれ、同じコマンドを再実行すると中断箇所から再開します。

> **注：** リポジトリのサンプル (`samples/video.json`) を未確認の YouTube チャンネルで実行すると、カスタムサムネイルのステップで停止し (カスタムサムネイルには[確認済みチャンネル](https://www.youtube.com/verify)が必要)、動画は非公開のまま残ります。

対話プロンプトの代わりにスキーマ検証済みの JSON ファイルでアップロードする場合は、次のように実行します。

```bash
ytup schema --output ytup.schema.json
ytup validate video.json
ytup upload --video my-video.mp4 --meta video.json --dry-run
ytup upload --video my-video.mp4 --meta video.json
```

## 5. アップロード済み動画の編集をプレビューする

アップロード完了後、メタデータ、ローカライズ、サムネイル、字幕、再生リスト、公開設定の変更を適用前にプレビューできます。

```bash
ytup update \
  --video-id https://youtu.be/<video-id> \
  --title "Updated title" \
  --dry-run
```

`upload --dry-run` とは異なり、`update --dry-run` は読み取り権限 (`youtube.readonly`) でサインインして YouTube から現在の設定値を取得し、変更前後の差分を表示します。

## 次のステップ

- 詳しい手順は[動画のアップロード](../guides/uploading.md)と[アップロード済み動画の更新](../guides/updating.md)を参照してください。
- 複数チャンネルや再利用可能な設定を管理するには、[プロファイルとアップロード既定値](../guides/profiles-and-defaults.md)を参照してください。
- スクリプトや CI での自動化は[スクリプトと自動化](../guides/automation.md)を、コーディングエージェントとの連携は[AI エージェントでの利用](../guides/ai-agent-skills.md)を参照してください。
