# 更新已上传的视频

从终端编辑已上传 YouTube 视频的元数据、本地化内容、自定义缩略图、字幕、播放列表或可见性，并在写入前预览变更前后差异与配额估算。

## 常见工作流

通过视频 ID 或 URL（支持 `youtu.be`、`watch?v=`、`shorts/`、`live/`、`embed/` 或 YouTube Studio URL）修改标题和标签：

```bash
ytup update \
  --video-id https://youtu.be/dQw4w9WgXcQ \
  --title "Updated title" \
  --tags dotnet ai
```

通过先前使用 `ytup` 在当前配置文件中上传过的本地文件解析视频 ID：

```bash
ytup update \
  --video demo.mp4 \
  --description-file description.md
```

复用上传元数据文件（指定 `--video-id` 时会忽略 `"video"` 字段，并跳过未改动的缩略图和字幕），或打开交互式字段选择编辑器：

```bash
# 复用上传元数据文件
ytup update --video-id dQw4w9WgXcQ --meta video.json

# 交互式字段选择编辑器
ytup update --video-id dQw4w9WgXcQ
```

在不执行任何写入的情况下预览变更前后差异（需要具备读取权限的登录状态）：

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --title "New title" \
  --dry-run
```

仅更新某一种语言的本地化标题（保留该语言原有简介及其他语言），或移除一种语言：

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --localized-title "ko=수정된 한국어 제목"
```

```bash
ytup update --video-id dQw4w9WgXcQ --remove-localization ja
```

替换现有的非自动识别（non-ASR）字幕轨道（或新增轨道），并调整所属播放列表：

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --caption ko=ko-fixed.srt \
  --playlist PLnew... \
  --remove-playlist PLold...
```

清空可选字段或取消定时发布：

```bash
ytup update \
  --video-id dQw4w9WgXcQ \
  --clear-description \
  --clear-tags
```

```bash
ytup update --video-id dQw4w9WgXcQ --privacy private
```

## 关键行为

- **仅变更指定的字段**：`ytup update` 先通过 `videos.list` 读取视频当前元数据，仅合并显式指定的字段（**命令行选项 > `--meta` JSON > 当前 YouTube 值**），在单次 `videos.update` 调用（50 个配额单位）中仅提交发生变化的 part；如果没有实质差异，则不执行写入并以 `0` 正常退出。
- **绝不应用配置文件默认值**：`ytup defaults` 仅适用于 `ytup upload`，因此编辑单个字段绝不会用配置文件默认值覆盖已上传视频的现有设置。
- **复用 `--meta` JSON**：
  - 指定 `--video-id` 时，文件中的 `"video"` 属性会被忽略（即使该本地视频文件已不存在）。
  - 如果命令行既未传入 `--video-id` 也未传入 `--video`，`ytup` 会根据 `--meta` 中的 `"video"` 属性，在当前配置文件的上传状态中查找已保存的视频 ID。
  - `--meta` 中指纹与已保存上传状态一致的缩略图和字幕会自动跳过。传入 `--force-thumbnail`，或在命令行显式传入 `--thumbnail`、`--caption`，可强制重新上传。
  - 在 `--meta` 中设置 `"description": ""` 或 `"tags": []`（或传入 `--clear-description` / `--clear-tags`）会在更新时清空对应字段。
- **本地化按语言合并**：更新已有语言的标题时会保留 YouTube 上该语言原有的简介（反之亦然），且不影响其他语言。新增语言时必须同时提供标题和简介。`--remove-localization <lang>` 可删除单个语言，包括移除最后一个非默认语言本地化。详见[多语言标题与简介](localizations.md)。
- **字幕与播放列表**：
  - `--caption lang=file` 会通过 `captions.update`（450 个配额单位，**上限 20 MiB**）替换已上传的同语言字幕轨道，或通过 `captions.insert`（400 个配额单位，上限 100 MiB）新增轨道。自动语音识别（ASR）字幕轨道会被忽略，绝不会被替换。
  - `--playlist` 会先通过 `playlistItems.list` 检查当前归属，仅将视频添加到尚未加入的播放列表（每个 50 个配额单位）。`--remove-playlist` 通过 `playlistItems.delete` 移除匹配项（每个 50 个配额单位）。
- **频道不匹配警告**：如果目标视频不属于当前配置文件已登录的 YouTube 频道，`ytup` 会输出警告（在 `--json` 输出中设置 `channelMismatch: true`），因为 YouTube 通常会返回 HTTP 403 拒绝写入。应用前切换配置文件或传入 `--profile <name>`。
- **取消定时发布**：仅传入 `--privacy private`（或 `unlisted`/`public`）而不传 `--publish-at` 会取消现有定时发布计划；省略可见性选项则会保留原有计划。
- **最小权限原则**：
  - `--dry-run` 仅需 `youtube.readonly`（仅在需要检查字幕时才额外需要 `youtube.force-ssl`）。
  - 仅更新缩略图需要 `youtube.readonly` 和 `youtube.upload`。
  - 写入元数据、本地化内容、字幕和播放列表需要 `youtube.force-ssl`。

完整的 `update` 选项表参见[命令与选项](../reference/commands.md#update-命令)，配额消耗和 YouTube 平台约束（如标题测试与对比实验锁定）参见[YouTube API 限制与配额](../reference/limits-and-quota.md)。
