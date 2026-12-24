# 多言語タイトルと説明文 (ローカライズ)

`localizations` を使って多言語のタイトルと説明文を 1 回のアップロードでまとめて登録し、後から `ytup update` で言語をマージ・削除できます。

## 必須の既定言語 (`language`)

`localizations` が空でない場合、YouTube では動画の主言語 (`language`) の設定が必須です。`language` には `en`、`ko`、`en-US` などの BCP-47 言語コードを指定し、`snippet.defaultLanguage` と `snippet.defaultAudioLanguage` の両方に設定されます。

- `language` は `--language`、`--meta` JSON の `"language"`、または `ytup defaults set --language <code>` で指定できます。
- `localizations` が設定されているのに `language` が省略されている場合、`ytup validate` では**警告**になり (後から `--language` やプロファイル既定値で補完できるため)、`ytup upload` では**エラー**になります。
- `localizations` 配下の各キーは、`language` とは異なる一意の BCP-47 言語コードである必要があります (大文字・小文字を区別せずに比較されます)。

## JSON でローカライズを作成する

メタデータファイルに `localizations` マップを追加します。各言語エントリには `title` (1–100 文字) と、`description` または `descriptionFile` のいずれか一方 (併用不可、空でない 1–5,000 文字) が必須です。

```json
{
  "$schema": "https://justinyoo.github.io/ytup/schemas/ytup.schema.json",
  "title": "Building AI apps with .NET",
  "descriptionFile": "description.md",
  "language": "en",
  "localizations": {
    "ko": {
      "title": ".NET으로 AI 앱 만들기",
      "descriptionFile": "description-ko.md"
    },
    "ja": {
      "title": ".NET で AI アプリを構築する",
      "description": ".NET と YouTube Data API を使ったデモ動画です。"
    }
  }
}
```

- 相対パスの `descriptionFile` は、その JSON ファイルが置かれているフォルダーを基準に解決されます。
- 重複する言語キー (`ko` と `KO` のように大文字・小文字のみ異なるキーを含む) や `null` エントリはパース時にエラーとして拒否されます。
- `localizations` は同じ `videos.insert` リクエスト内で送信されるため、**追加のクォータ消費は 0 ユニット**です。

## コマンドラインでローカライズを渡す

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-title "ja=.NET で AI アプリを構築する" \
  --localized-description-file ko=description-ko.md \
  --localized-description "ja=.NET を使った AI アプリのデモです。"
```

- `--localized-title`、`--localized-description`、`--localized-description-file` は繰り返し指定でき、スペース区切りで複数の `lang=value` ペアを渡すこともできます。
- CLI フラグは `--meta` JSON と言語単位 (大文字・小文字を区別せず) でマージされ、同じ言語内ではフィールド単位でマージされます。そのため、`--localized-title "ko=..."` を指定すると JSON 側の韓国語タイトルのみを上書きし、`descriptionFile` はそのまま維持できます。
- 1 つのコマンドで同じ言語に対して `--localized-description` と `--localized-description-file` を併用しないでください。

## アップロード済み動画のローカライズを更新・削除する

`ytup update` を使うと、他の言語に影響を与えずに特定言語の追加・編集・削除ができます。

韓国語のタイトルのみを更新する例 (既存の韓国語説明文と他言語は保持):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

新しい言語を追加する例 (タイトルと説明文の両方が必須):

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ja=新しいタイトル" \
  --localized-description-file ja=description-ja.md
```

言語を削除する例 (最後の非既定言語ローカライズの削除にも対応):

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

`ytup` は `videos.list` で取得した YouTube 上の現在のローカライズ情報へ編集内容をマージします。最後の非既定言語ローカライズを削除する場合、空のマップ `{}` が YouTube に無視されるのを防ぐため、`ytup` は既定言語エントリのみを含むマップを送信して削除対象言語をクリアします。

## 再生リストのローカライズ

`ytup playlist create` と `ytup playlist update` でも、同じ `--language`、`--localized-title`、`--localized-description`、`--localized-description-file` オプション (および `--meta` 経由の対応する JSON フィールド) を使用でき、`ytup playlist update` では `--remove-localization` にも対応しています。

- 再生リストのタイトル (既定・ローカライズの両方) は **1–150 文字**で、`<`、`>`、および Unicode 行区切り文字 (`U+2028`) は使用できません。
- ローカライズされた再生リストの説明文は**任意**です (省略した場合は空の説明文として保存されます)。
- `ytup playlist update` は必ず最初に YouTube 上の現在の再生リストを読み取り、未変更のローカライズを保持するため、他のフィールドを編集しても既存の翻訳が消去されることはありません。詳しくは[再生リストの管理](playlists.md)を参照してください。

## 検証ルールと YouTube API の制約

- **マルチバイト文字の説明文**: YouTube の現行ドキュメントでは上限を 5,000 文字としていますが、以前の API ドキュメントでは 5,000 UTF-8 バイト (日本語・韓国語・中国語で約 1,666 文字) と記載されていました。そのため、`ytup` は既定・ローカライズの両方の説明文に対して、5,000 文字超でエラー、5,000 UTF-8 バイト超で警告を出します。
- **`<` と `>` の禁止**: ローカライズ版のタイトルと説明文でも山括弧は使用できません。
- **YouTube Data API v3 で未対応の機能**: 吹き替え (多言語) 音声トラック、言語別サムネイル、言語別タグには公開 YouTube Data API v3 エンドポイントが存在しないため、デスクトップ版 YouTube Studio で設定する必要があります。

すべての制限事項については[YouTube API の制限とクォータ](../reference/limits-and-quota.md)を参照してください。
