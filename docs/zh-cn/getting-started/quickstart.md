# 快速开始

无需登录即可在本地预览上传计划，随后连接自建 Google OAuth 客户端，并从终端上传或编辑首个 YouTube 视频。

## 1. 安装 `ytup`

选择 npm（Node.js 22+，无需 .NET 运行时）或 .NET 全局工具（.NET 10 SDK+）：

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

其他安装选项、平台详情以及从源码构建方法参见[安装指南](installation.md)。

## 2. 无需登录预览上传计划

无需创建 Google Cloud 项目，也不会向 `~/.ytup` 写入任何文件，即可在本地验证元数据并查看上传计划、所需权限和配额估算。

在存储库的本地克隆目录中运行：

```bash
ytup upload --meta samples/video.json --dry-run
```

或使用自己的视频文件：

```bash
ytup upload \
  --video my-video.mp4 \
  --title "My video" \
  --dry-run
```

`upload --dry-run` 会在本地完成全部校验，输出计划执行的步骤，以退出代码 `0` 结束，且不会访问 YouTube 或修改 `~/.ytup`。

## 3. 一次性配置 Google Cloud OAuth

按 [Google Cloud 配置](google-cloud-setup.md) 在 Google Cloud 项目中创建**桌面应用**（Desktop app）OAuth 客户端并下载其 JSON 文件，然后安装并登录：

```bash
ytup auth init
ytup auth login
ytup auth status
```

`ytup auth init` 会在下载文件夹中查找最新的 `client_secret*.json`，将其以仅限当前用户可读写的权限安装到 `~/.ytup/client_secret.json`，并删除原下载文件。`ytup auth login` 会打开浏览器，提示输入配置文件名称（默认为 `default`）并完成登录。

## 4. 上传首个视频

仅传入视频文件运行 `ytup upload`，按交互提示完成其余配置：

```bash
ytup upload --video my-video.mp4
```

`ytup` 会先验证输入内容，展示包含目标配置文件、账号、频道、执行步骤和配额的摘要，并请求确认。随后以**私享**状态上传视频，附加缩略图、字幕和播放列表，最后才应用最终可见性或定时发布设置。若任意步骤失败，视频会保持私享状态；重新运行相同命令即可从中断处续传。

> **说明：** 在未验证的 YouTube 频道上运行存储库示例（`samples/video.json`）会在自定义缩略图步骤停止（自定义缩略图需要[已验证频道](https://www.youtube.com/verify)），并将视频保持为私享状态。

如需使用带 JSON Schema 验证的 JSON 文件代替交互式提示驱动上传：

```bash
ytup schema --output ytup.schema.json
ytup validate video.json
ytup upload --video my-video.mp4 --meta video.json --dry-run
ytup upload --video my-video.mp4 --meta video.json
```

## 5. 预览对已上传视频的编辑

视频上传完成后，可在实际应用变更前预览元数据、本地化内容、缩略图、字幕、播放列表或可见性的修改：

```bash
ytup update \
  --video-id https://youtu.be/<video-id> \
  --title "Updated title" \
  --dry-run
```

与 `upload --dry-run` 不同，`update --dry-run` 会使用只读权限（`youtube.readonly`）登录，从 YouTube 获取视频当前值并输出变更前后差异。

## 后续步骤

- 阅读[上传视频](../guides/uploading.md)和[更新已上传的视频](../guides/updating.md)了解完整工作流。
- 在[配置文件与上传默认值](../guides/profiles-and-defaults.md)中配置多个频道及可复用的默认设置。
- 借助[脚本与自动化](../guides/automation.md)在脚本或 CI 中实现自动化上传，或通过[与 AI 代理配合使用](../guides/ai-agent-skills.md)接入编程代理。
