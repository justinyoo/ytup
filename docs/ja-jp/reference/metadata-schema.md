# JSON メタデータとスキーマ

`ytup` の動画および再生リスト用 JSON メタデータ形式、VS Code でのスキーマ補完、パス解決、値のマージ優先順位のリファレンスです。

## メタデータファイルの例

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "video": "demo.mp4",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    }
  },
  "thumbnail": "thumb.png",
  "captions": [
    { "lang": "en", "file": "en.srt", "name": "English" }
  ],
  "playlist": "PL...",
  "selfDeclaredMadeForKids": false,
  "containsSyntheticMedia": false,
  "publish": {
    "privacy": "public",
    "at": "2028-01-15T09:00:00+09:00"
  }
}
```

10 秒のテスト動画、英語・韓国語の説明文、韓国語ローカライズ、サムネイル、字幕を含む完全な動作サンプルが [`samples/video.json`](../../../samples/video.json) にコミットされています。アップロード前に任意のファイルをローカルで検証できます。

```bash
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
```

## スキーマフィールド

| フィールド | 型 | 説明 |
| --- | --- | --- |
| `$schema` | `string` | エディターの補完・検証に使う JSON Schema の URL または相対パス (任意)。 |
| `video` | `string` | 動画ファイルのパス。`--video` または対話プロンプトで指定する場合は JSON 内では省略可能。`ytup update` で `--video-id` 指定時は無視されます。 |
| `title` | `string` | 動画タイトル (1–100 文字、`<` と `>` は不可)。 |
| `description` | `string` | インラインの説明文 (最大 5,000 文字、`<` と `>` は不可)。`descriptionFile` と併用不可。 |
| `descriptionFile` | `string` | `.txt` または `.md` 形式の説明文ファイルのパス (最大 64 KB)。`description` と併用不可。 |
| `tags` | `string[]` | タグの配列 (YouTube の計算式で合計最大 500 文字)。 |
| `category` | `string` | 数値カテゴリ ID (`"28"` など) または定義済みカテゴリ名 (`"Science & Technology"` など)。 |
| `language` | `string` | BCP-47 言語コード (`"en"`、`"ko"`、`"en-US"` など)。`snippet.defaultLanguage` と `snippet.defaultAudioLanguage` の両方に設定されます。`localizations` 指定時は必須です。 |
| `localizations` | `object` | 一意の BCP-47 言語コードをキーとし、`{ "title": string, "description"?: string, "descriptionFile"?: string }` を値とするマップ。各エントリに `title` と、`description` または `descriptionFile` のいずれか一方が必須です。 |
| `thumbnail` | `string` | カスタムサムネイル画像 (`.jpg`、`.jpeg`、または `.png`) のパス。 |
| `captions` | `object[]` | `{ "lang": string, "file": string, "name"?: string }` 形式の字幕トラック配列。 |
| `playlist` | `string` | 再生リスト ID または `list=` を含む URL。 |
| `selfDeclaredMadeForKids` | `boolean` | `status.selfDeclaredMadeForKids` を設定します。未指定の場合は送信されません。 |
| `containsSyntheticMedia` | `boolean` | `status.containsSyntheticMedia` を設定します。未指定の場合は送信されません。 |
| `embeddable` | `boolean` | `status.embeddable` を設定します。未指定の場合は送信されません。 |
| `publicStatsViewable` | `boolean` | `status.publicStatsViewable` を設定します。未指定の場合は送信されません。 |
| `license` | `string` | `"youtube"` または `"creativeCommon"`。未指定の場合は送信されません。 |
| `publish` | `object` | `{ "privacy"?: "private" \| "unlisted" \| "public", "at"?: string }`。省略した場合、`upload` では動画は `private` のままになります。 |

## パースとパス解決

- **厳格なプロパティチェック**: 未定義のプロパティはエラー (終了コード `2`) となり、`"titel"` のようなスペルミスを即座に検出します。
- **コメントと末尾カンマ**: JSONC のコメント (`//`、`/* ... */`) と末尾カンマを使用できます。
- **ローカライズキーの安全性**: 重複する `localizations` キー (大文字・小文字のみ異なるキーを含む) や `null` エントリは、前の値を黙って上書きするのではなくパース時にエラーとして拒否されます。
- **相対パスの解決**: JSON メタデータファイル内の相対パス (`video`、`descriptionFile`、`localizations.<lang>.descriptionFile`、`thumbnail`、`captions[].file`) は **JSON ファイルが置かれているフォルダー**を基準に解決されます。コマンドラインで渡した相対パスやプロンプトで入力した相対パスは**カレントディレクトリ**を基準に解決されます。
- **ファイルサイズとセキュリティ**: メタデータファイルの上限は 1 MB で、[`InputFileGuard`](../architecture/security.md#入力ファイル)経由で開かれます。

## 値のマージ優先順位

### `ytup upload` 実行時

値はフィールド単位で次の順序に従ってマージされます。

**CLI オプション > JSON メタデータ (`--meta`) > 対話プロンプト > プロファイルのアップロード既定値 (`ytup defaults`) > 組み込み既定値 (`privacy: private`)**

- `description` と `descriptionFile` は 1 つのフィールドとして扱われ、`--description` は JSON やプロファイル既定値の `descriptionFile` を上書きします (逆も同様)。
- `localizations` は大文字・小文字を区別せず言語単位でマージされ、同じ言語内では `title` と `description`/`descriptionFile` がフィールド単位でマージされます。そのため、`--localized-title` で JSON エントリのタイトルのみを上書きしつつ `descriptionFile` を保持できます。
- `--caption` エントリは同一言語の JSON エントリを置き換え、他のトラックはそのまま維持します。
- `--privacy` または `--publish-at` を指定すると、`--privacy private` と JSON 側の予約設定が混在しないよう、`publish` 設定全体が置き換わります。
- どのソースでも設定されなかった任意フィールドは API ペイロードから省略され、YouTube 側の既定値が適用されます。

### `ytup update` 実行時

**CLI オプション > JSON メタデータ (`--meta`) > YouTube の現在値** (編集フラグを渡さない場合は **対話的なフィールド選択 > YouTube の現在値**)。

- プロファイルのアップロード既定値 (`ytup defaults`) は `ytup update` では**一切**適用されません。
- `--meta` で `"description": ""` または `"tags": []` を指定すると、YouTube 上の該当フィールドがクリアされます。

### `ytup playlist create` および `ytup playlist update` 実行時

- **`playlist create`**: **CLI オプション > JSON メタデータ (`--meta`) > 対話プロンプト > 組み込み既定値 (`privacy: private`)**。
- **`playlist update`**: **CLI オプション > JSON メタデータ (`--meta`) > YouTube の現在値**。`--meta` で `"description": ""` または `"language": ""` を指定すると、YouTube 上の該当フィールドがクリアされます (`language` のクリアはローカライズが 1 件も残っていない場合のみ許可されます)。
- `description`/`descriptionFile` および `localizations` は、`upload` や `update` と同じフィールド単位のマージルールに従います。プロファイルのアップロード既定値 (`ytup defaults`) は `ytup playlist` コマンドには一切適用されません。

## 再生リストメタデータ JSON (`--meta`)

再生リストコマンド (`ytup playlist create` および `ytup playlist update`) は、YouTube の再生リストのルール (最大 150 文字のタイトル、任意のローカライズ説明文、非推奨の `tags` はなし) に合わせた専用の JSON Schema ([`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json)) を使用します。

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json",
  "title": "Sample Playlist",
  "descriptionFile": "description.md",
  "privacy": "private",
  "language": "en",
  "localizations": {
    "ko": {
      "title": "샘플 재생목록",
      "descriptionFile": "description-ko.md"
    }
  }
}
```

動作するサンプルフィクスチャが [`samples/playlist.json`](../../../samples/playlist.json) にコミットされています。YouTube に接続せずにローカルで検証・プレビューできます。

```bash
ytup validate --playlist samples/playlist.json
ytup playlist create --meta samples/playlist.json --dry-run
```

| フィールド | 型 | 説明 |
| --- | --- | --- |
| `$schema` | `string` | エディターの補完・検証に使う JSON Schema の URL または相対パス (任意)。 |
| `title` | `string` | 再生リストのタイトル (1–150 文字、`<`、`>`、`U+2028` は不可)。`playlist create` では必須です。 |
| `description` | `string` | インラインの説明文 (最大 5,000 文字、`<` と `>` は不可)。`descriptionFile` と併用不可。`playlist update` で `""` を指定するとクリアされます。 |
| `descriptionFile` | `string` | `.txt` または `.md` 形式の説明文ファイルのパス (最大 64 KB)。相対パスは JSON ファイルが置かれているフォルダーを基準に解決されます。`description` と併用不可。 |
| `privacy` | `string` | `"private"` (作成時の既定値)、`"unlisted"`、または `"public"`。 |
| `language` | `string` | BCP-47 言語コード (`snippet.defaultLanguage`)。`localizations` 指定時は必須です。ローカライズが 1 件も残っていない場合、`playlist update` で `""` を指定するとクリアされます。 |
| `localizations` | `object` | 一意の BCP-47 言語コードをキーとし、`{ "title": string, "description"?: string, "descriptionFile"?: string }` を値とするマップ。各エントリに `title` が必須で、`description` と `descriptionFile` は任意かつ併用不可です。 |

## JSON Schema の利用と生成

各スキーマは C# の `VideoMetadata` および `PlaylistMetadata` レコードから `System.Text.Json.Schema.JsonSchemaExporter` で直接生成され、[`schemas/ytup.schema.json`](../../../schemas/ytup.schema.json) および [`schemas/ytup-playlist.schema.json`](../../../schemas/ytup-playlist.schema.json) としてコミットされています (いずれかのコミット済みファイルがモデルと乖離するとテストが失敗します)。

ローカルファイルを生成せずにエディター補完を使うには、`"$schema"` にホスト版ドキュメント URL (`https://justinyoo.github.io/ytup/schemas/ytup.schema.json` または `https://justinyoo.github.io/ytup/schemas/ytup-playlist.schema.json`) または GitHub の Raw URL を指定してください。

オフライン編集を行う場合やインストール済み `ytup` のバージョンに厳密に合わせたい場合は、ローカルコピーを生成します。

```bash
ytup schema --output ytup.schema.json
ytup schema --playlist --output ytup-playlist.schema.json
```
