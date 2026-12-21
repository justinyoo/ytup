# プロファイルとアップロード既定値

名前付きプロファイルを使って複数の Google アカウントと YouTube チャンネル (ブランド アカウントのチャンネルを含む) を管理し、プロファイルごとに再利用可能なチャンネル標準のアップロード既定値を保存できます。

## プロファイルと複数アカウント

**プロファイル**とは、1 つの Google アカウントと 1 つの YouTube チャンネルを表す名前付きのサインイン単位です。既存の単一アカウントのサインインは、移行作業なしで自動的に `default` プロファイルとして検出されます。

### 命名ルール

プロファイル名には**ケバブケース (kebab-case)** を使用し、**大文字・小文字を区別せずに照合**し、**入力時の大文字・小文字を保持して表示**します。

- 使用可能な文字: ASCII 英字 (`a`–`z`、`A`–`Z`)、数字 (`0`–`9`)、単一のハイフン (`-`)、最大 64 文字。
- 先頭の数字も使用できます (例: `2nd-channel`、`work`、`matdaAIga`、`team-2026`)。
- 照合時は大文字・小文字を区別しません (`--profile matdaaiga` で `matdaAIga` に一致) が、表示には入力時の大文字・小文字が保持されます (`default` は常に小文字です)。
- `default` は最初のプロファイル作成時の推奨名 (およびプロファイル導入前サインインの自動検出名) に過ぎず、他のプロファイルと同様に削除できます。
- 先頭・末尾のハイフン (`-work`、`work-`)、連続するハイフン (`work--2`)、スペース、パス区切り文字、64 文字を超える名前、OS の予約デバイス名 (`con`、`nul`、`com1` など) は拒否されます。

### プロファイルの選択と切り替え

プロファイルは次の優先順位で解決されます。

1. コマンドラインの `--profile <name>`
2. `YTUP_PROFILE` 環境変数
3. `ytup auth switch --profile <name>` で保存されたアクティブプロファイル (初回の `ytup auth login` で自動設定、または従来のサインインがある場合は `default`)

対話モードでの `ytup auth login` の動作:

- **初回サインイン (プロファイル未作成)**: プロファイル名 (既定値: `default`) の入力を求め、そのプロファイルをアクティブにします。
- **アクティブプロファイルが期限切れまたはサインアウト済み**: アクティブプロファイルへ直接再サインインします。
- **アクティブプロファイルがサインイン済み** (`--profile` や `--force` なし): キャンセル、新規プロファイル追加 (`default`、`default-1`、…を提案)、または再サインインの選択肢を表示します。`--profile` を指定している場合は、再サインイン前に `[y/N] (N)` で確認します。
- **非アクティブなプロファイルへのサインイン**: `--switch` を付けると即座にアクティブ化します。付けない場合、対話ターミナルでは `Switch active profile to '<name>'? [y/N] (N)` と確認します。

プロファイルのサインイン、切り替え、一覧確認:

```bash
# 初回サインイン: プロファイル名 (既定値: 'default') の入力を求め、
# アクティブプロファイルに設定します
ytup auth login

# 2 つ目のアカウントまたはブランド アカウントのチャンネルでサインインする
# (--switch を付けると即座にアクティブ化)
ytup auth login --profile work --switch

# 後からアクティブプロファイルを切り替える (既存プロファイルのみ指定可能)
ytup auth switch --profile work

# 全プロファイル、アクティブプロファイル、または特定プロファイルを確認する
ytup auth list
ytup auth status
ytup auth status --profile work
```

アクティブプロファイルを切り替えずに別プロファイルへ単発でアップロード・更新する例:

```bash
ytup upload \
  --profile work \
  --video demo.mp4 \
  --title "Work demo"
```

プロファイルのサインアウトまたは完全削除:

```bash
# 1 つのプロファイル、またはサインイン済みの全プロファイルをサインアウトする
# (アップロード既定値と OAuth クライアントファイルは保持されます)
ytup auth logout --profile work
ytup auth logout --all

# プロファイルを完全に削除する (トークン、既定値、保存済み進捗、
# およびプロファイル別の OAuth クライアント)
ytup auth remove --profile work
```

アップロード進捗はプロファイル単位で分離されているため、同じ動画ファイルを複数のチャンネルへアップロードしても、2 つ目のチャンネルで「Nothing to do」と誤判定されることはありません。特定のプロファイルに専用の Google Cloud プロジェクトとクォータを割り当てるには、[プロファイル別の OAuth クライアント (任意)](../getting-started/google-cloud-setup.md#プロファイル別の-oauth-クライアント-任意)を参照してください。

## プロファイルのアップロード既定値

各プロファイルに再利用可能なチャンネル単位の既定値を保存しておくと、プロファイルを切り替えるだけでそのチャンネルの標準設定が自動的に適用されます。

`work` プロファイルの既定値を設定する例:

```bash
ytup defaults set --profile work \
  --category "Science & Technology" \
  --language ko \
  --tags dotnet ai \
  --playlist "PL..." \
  --privacy unlisted \
  --made-for-kids false \
  --description-file ./channel-footer.md
```

既定値のプレビュー、確認、クリア:

```bash
# 保存前に変更内容をプレビューする
ytup defaults set --profile work --privacy public --dry-run

# アクティブまたは指定プロファイルの既定値を表示する
# ('show' は省略可能)
ytup defaults
ytup defaults show --profile work

# 個別のフィールドまたはすべての既定値をクリアする
ytup defaults clear --profile work --description --tags
ytup defaults clear --profile work --all
```

### 対応する既定値フィールド

`--description` (`-d`)、`--description-file` (絶対パスとして保存)、`--tags`、`--category`、`--language`、`--playlist`、`--privacy` (`private`、`unlisted`、`public`)、`--made-for-kids`、`--synthetic-media`、`--embeddable`、`--public-stats-viewable`、`--license`。

動画ごとに異なるフィールド (`--video`、`--title`、`--localized-title`、`--localized-description`、`--localized-description-file`、`--thumbnail`、`--caption`、`--publish-at`) は意図的に対象外としています。

### 既定値の動作

- `defaults set` は既存の既定値に差分マージされ、保存前にすべてのフィールドを検証します。`--description` を設定すると保存済みの `--description-file` が置き換わり、逆も同様です。
- `ytup upload` の実行時は、CLI オプション、`--meta` JSON の値、対話プロンプトの入力がフィールド単位でプロファイル既定値を上書きします (`description` と `tags` を含む)。詳しくは[値のマージ優先順位](../reference/metadata-schema.md#値のマージ優先順位)を参照してください。
- 対話ガイドモード (`ytup upload`) での挙動:
  - 説明文エディターを開かずにスキップすると既定の説明文が保持されます。エディターを開くと、既定の説明文または説明文ファイルの内容が編集可能なテンプレートとしてあらかじめ入力されます。
  - タグを空のままにすると既定のタグが保持されます。
  - 公開設定の選択画面では既定の公開設定が先頭に表示されます。
- プロファイルのアップロード既定値は **`ytup upload` のみに適用**され、`ytup update` には適用されません。
- 既定値は `ytup auth logout` および `ytup auth logout --all` を実行しても保持され、`ytup defaults clear` または `ytup auth remove` によってのみ削除されます。
