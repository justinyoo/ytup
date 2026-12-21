# 上传视频

通过交互式提示、命令行选项或 JSON 元数据文件上传、配置并发布或定时发布 YouTube 视频，失败时自动按步骤续传。

每次上传都会先对照 YouTube 的限制完成本地验证，先以**私享**（`private`）状态上传，再附加缩略图、字幕和播放列表，最后才更改为 `unlisted`、`public` 或定时发布。如果任何步骤失败或中断，视频会保持私享状态。

## 交互模式

不带元数据选项直接运行 `ytup upload`，逐步填写所有字段：

```bash
ytup upload
```

- 如果仅传入视频文件（`ytup upload --video demo.mp4`），`ytup` 会跳过文件选择并继续询问其余项：标题、简介、标签、缩略图、字幕、可选的多语言本地化标题与简介，以及隐私状态或定时发布时间。
- 简介会使用 `$VISUAL` 或 `$EDITOR` 打开；未设置时，Windows 回退到记事本（Notepad），其他系统回退到 `nano` 或 `vi`。如果编辑器立即返回（例如未带 `--wait` 的 VS Code 或多标签页记事本），`ytup` 会等待按下 Enter 键后再读取。
- 如果选择添加多语言本地化内容，`ytup` 会先提示输入默认 `language`（除非配置文件默认值已设置），然后逐一询问每种语言的语言代码、标题和必填简介（可在编辑器中撰写，或从 `.txt`/`.md` 文件读取）。
- 当配置文件已配置[上传默认值](profiles-and-defaults.md#配置文件上传默认值)时：跳过简介编辑器将保留默认简介；打开编辑器会预填默认简介作为可编辑模板；标签留空将保留默认标签；默认隐私状态会排在可见性选择器的首位。
- 开始上传前，`ytup` 会打印目标配置文件、账号、频道、执行步骤、所需权限范围和配额估算摘要，并请求确认。

## 命令行选项

对于一次性上传或 Shell 脚本，可以直接通过命令行传入元数据：

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --tags dotnet ai \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-description-file ko=description-ko.md \
  --thumbnail thumb.png \
  --caption en=en.srt ko=ko.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2028-01-15T09:00:00+09:00
```

- 在 GitHub 上阅读时，PowerShell 用户需将行尾续行符 `\` 替换为反引号（`` ` ``），或将整条命令合并为一行（在文档网站上可直接切换到 **PowerShell** 选项卡）。
- 常用简写：`-v` 对应 `--video`，`-m` 对应 `--meta`，`-t` 对应 `--title`，`-d` 对应 `--description`，`-y` 对应 `--yes`。
- `--tags`、`--caption`、`--localized-title`、`--localized-description` 和 `--localized-description-file` 支持以空格分隔传入多个值，也支持重复使用选项。标签还可以用逗号分隔；包含空格的值需用引号括起。
- `--publish-at` 必须是将来的时间（未指定 UTC 偏移时按本地时间解析）。YouTube 仅支持定时公开（`public`）发布。
- 只要传入除 `--video` 之外的任意元数据选项，`ytup` 仅会提示输入仍缺失的必填项：视频文件、标题，以及设置了 `localizations` 时的 `language`（除非配置文件默认值已提供）。

所有 `upload` 选项参见[命令与选项](../reference/commands.md#upload-命令)。

## JSON 元数据

将可复用的上传元数据保存在 JSON 文件中，并在 VS Code 中利用 JSON Schema 进行验证和自动补全：

```bash
# 可选：以 0 配额在本地验证
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
ytup upload --video demo.mp4 --meta video.json
```

命令行选项会逐字段覆盖 JSON 元数据，且两者都会覆盖配置文件上传默认值。完整的架构示例、合并优先级和路径解析规则参见[JSON 元数据与架构](../reference/metadata-schema.md)。

可通过 [`samples/`](../../../samples/) 中的内置示例（包含一段 10 秒测试视频、多语言简介、缩略图和字幕）先行体验：

```bash
ytup upload --meta samples/video.json --dry-run
```

## 断点续传与 `--restart`

在任意提示或步骤中按 Ctrl+C，`ytup` 会优雅中止并以退出代码 `130` 退出。若命令未立即停止，间隔半秒后再次按 Ctrl+C 即可强制退出。

`ytup` 会在每个步骤完成后保存上传进度，并按配置文件相互隔离：

- **失败或按 Ctrl+C 后继续上传**：排除故障原因（例如为自定义缩略图验证频道或恢复网络连接）后，重新运行完全相同的命令。已完成的步骤会自动跳过，中断的文件上传则会利用已保存的可续传上传会话继续传输。
- **重复上传保护**：如果该视频文件在当前配置文件下的所有步骤均已完成，`ytup` 会直接报告现有视频 URL 并以退出代码 `0` 结束，避免重复上传。
- **修改已上传文件的元数据**：如果在文件上传完成后修改了 `title`、`description`、`tags`、`category`、`language`、`localizations` 或状态标志并重新运行 `ytup upload`，`ytup` 会警告这些变更未应用，并打印一条可直接执行的 `ytup update` 命令。
- **使用 `--restart` 重新上传**：忽略已保存的进度，将文件作为全新视频上传（先前上传的视频仍保留在 YouTube 上）。已保存的进度只会在正式上传开始前的一刻才清除，因此运行 `--restart --dry-run` 或拒绝确认提示都会完整保留原有进度。

验证规则与配额详情参见[YouTube API 限制与配额](../reference/limits-and-quota.md)，可续传上传流水线的内部机制参见[架构概览](../architecture/overview.md#上传流程)。
