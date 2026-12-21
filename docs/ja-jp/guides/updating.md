# アップロード済み動画の更新

ターミナルから、アップロード済み YouTube 動画のメタデータ、ローカライズ、カスタムサムネイル、字幕、再生リスト、公開設定を編集します。書き込み前に変更前後の差分とクォータ見積もりを表示します。

## よくあるワークフロー

動画 ID または URL (`youtu.be`、`watch?v=`、`shorts/`、`live/`、`embed/`、YouTube Studio の URL) を指定してタイトルとタグを編集します。

```bash
ytup update \
  --video-id https://youtu.be/dQw4w9WgXcQ \
  --title "Updated title" \
  --tags dotnet ai
```

選択中のプロファイルで以前に `ytup` でアップロードしたファイルから動画 ID を自動解決します。

```bash
ytup update \
  --video demo.mp4 \
  --description-file description.md
```

アップロード用のメタデータファイルを再利用するか (`--video-id` 指定時は `"video"` を無視し、未変更のサムネイルと字幕はスキップします)、対話形式のフィールド選択エディターを開きます。

```bash
# アップロード用メタデータファイルを再利用する
ytup update --video-id dQw4w9WgXcQ --meta video.json

# 対話形式のフィールド選択エディターを開く
ytup update --video-id dQw4w9WgXcQ
```

書き込みを行わずに変更前後の差分をプレビューします (読み取り権限でのサインインが必要です)。

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --title "New title" \
  --dry-run
```

特定の言語のローカライズタイトルのみを更新 (その言語の説明文や他言語は保持) したり、言語を削除したりします。

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

既存の非 ASR 字幕トラックを置換 (または新規追加) し、再生リストの所属を更新します。

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --caption ko=ko-fixed.srt \
  --playlist PLnew... \
  --remove-playlist PLold...
```

任意フィールドをクリアするか、予約公開をキャンセルします。

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --clear-description \
  --clear-tags
```

```bash
ytup update --video-id dQw4w9WgXcQ --privacy private
```

## 主な動作

- **指定したフィールドのみを変更**: `ytup update` は `videos.list` で動画の現在値を取得し、指定されたフィールドのみをマージします (**CLI オプション > `--meta` JSON > YouTube の現在値**)。変更があるパートのみを 1 回の `videos.update` 呼び出し (50 ユニット) で送信し、差分がなければ何も書き込まずに終了コード `0` で終了します。
- **プロファイルのアップロード既定値は適用されない**: `ytup defaults` は `ytup upload` 専用のため、1 つのフィールドを編集した際にプロファイル既定値で既存の動画設定が上書きされることはありません。
- **`--meta` JSON の再利用**:
  - `--video-id` が指定されている場合、JSON ファイル内の `"video"` プロパティは無視されます (そのローカル動画ファイルが存在しなくても問題ありません)。
  - コマンドラインで `--video-id` も `--video` も指定されていない場合は、`--meta` の `"video"` プロパティを使って選択中プロファイルのアップロード進捗から保存済みの動画 ID を検索します。
  - `--meta` に含まれるサムネイルと字幕のうち、保存済みアップロード状態のフィンガープリントと一致するものは自動的にスキップされます。再アップロードを強制したい場合は `--force-thumbnail` を指定するか、コマンドラインで `--thumbnail` または `--caption` を直接渡してください。
  - `--meta` で `"description": ""` または `"tags": []` を指定する (または `--clear-description` / `--clear-tags` を渡す) と、更新時にそれらのフィールドがクリアされます。
- **ローカライズは言語単位でマージ**: 既存言語のタイトルのみを更新すると YouTube 上のその言語の説明文は保持され (逆も同様)、他の言語にも影響しません。新しい言語を追加する場合はタイトルと説明文の両方が必要です。`--remove-localization <lang>` で個別の言語を削除でき、最後の非既定言語ローカライズも削除できます。詳しくは[多言語タイトルと説明文 (ローカライズ)](localizations.md)を参照してください。
- **字幕と再生リスト**:
  - `--caption lang=file` は、一致するアップロード済み字幕トラックがあれば `captions.update` (450 ユニット、**上限 20 MiB**) で置換し、なければ `captions.insert` (400 ユニット、上限 100 MiB) で新規追加します。自動音声認識 (ASR) の字幕トラックは無視され、置換されません。
  - `--playlist` はまず現在の登録状況を確認し (`playlistItems.list`)、未登録の再生リストにのみ動画を追加します (各 50 ユニット)。`--remove-playlist` は一致するアイテムを `playlistItems.delete` で削除します (各 50 ユニット)。
- **チャンネル不一致の警告**: 対象動画が、選択中プロファイルでサインインしている YouTube チャンネルと別のチャンネルに属している場合、`ytup` は警告を表示します (`--json` 出力では `channelMismatch: true` を設定)。通常、別チャンネルへの書き込みは YouTube から HTTP 403 で拒否されるため、適用前にプロファイルを切り替えるか `--profile <name>` を指定してください。
- **予約公開のキャンセル**: `--publish-at` を指定せずに `--privacy private` (または `unlisted` / `public`) を渡すと、既存の予約公開スケジュールがキャンセルされます。公開設定オプションを省略した場合は既存のスケジュールが維持されます。
- **最小権限のスコープ**:
  - `--dry-run` は `youtube.readonly` のみで動作します (字幕を検査する場合のみ `youtube.force-ssl` が必要です)。
  - サムネイルのみの更新は `youtube.readonly` と `youtube.upload` で実行できます。
  - メタデータ、ローカライズ、字幕、再生リストの書き込みには `youtube.force-ssl` が必要です。

`update` の全オプションは[コマンドとオプション](../reference/commands.md#update-コマンド)を、クォータコストや YouTube の制約 (タイトルのテストと比較 (Title Test & Compare) によるロックなど) は[YouTube API の制限とクォータ](../reference/limits-and-quota.md)を参照してください。
