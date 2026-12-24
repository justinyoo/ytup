# 脚本与自动化

结合 `--no-input`、`--yes`、限定范围的 `--dry-run`、机器可读的 `--json` 以及可预测的退出代码，在 Shell 脚本、CI 流水线和编程代理中可靠地驱动 `ytup`。

## 非交互式执行

机器可读检查与试运行预览：

```bash
ytup auth status --json
ytup validate video.json --json
```

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --dry-run --no-input --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --dry-run --no-input --json
```

非交互式正式执行：

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --no-input --yes --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --no-input --yes --json
```

- `--no-input` 会禁用所有交互提示且绝不打开浏览器：缺少必填值或未登录时分别以退出代码 `2` 或 `3` 退出。
- 在没有交互式终端的环境中，或只要传入了 `--json`，除非显式传入 `--yes`（`upload`、`update`、`playlist create`/`update`/`add`/`remove`/`move`）或 `--force`（更换不同客户端 ID 时的 `auth init`、`auth remove`），否则 `ytup` 会拒绝执行破坏性操作或实时 YouTube 写入。
- **接受 `--no-input` 的命令**：`auth init`、`auth remove`、`upload`、`update` 以及所有 `playlist` 子命令（`list`、`show`、`create`、`update`、`add`、`remove`、`move`）。其他所有命令在传入 `--json` 或无 TTY 运行时均为非交互式（注意：`auth login` 在需要登录时仍会打开浏览器完成用户 OAuth 授权）。

## 限定范围的 `--dry-run`

`--dry-run` 仅支持会预览文件、状态或 YouTube 变更的写入类命令：

- **支持**：`upload`、`update`、`playlist create`、`playlist update`、`playlist add`、`playlist remove`、`playlist move`、`auth init`、`auth logout`、`auth remove`、`defaults set` 和 `defaults clear`。
- **不支持**：只读命令（`auth status`、`auth list`、`defaults show`、`playlist list`、`playlist show`、`validate`、`schema`），以及 `auth login`（交互式 OAuth 流程）和 `auth switch`（仅切换当前配置文件指针）。

试运行的网络与写入保证：

- `upload --dry-run`、`playlist create --dry-run` 以及本地 `auth`/`defaults --dry-run` 命令**无需登录**，不访问任何外部服务，也不向 `~/.ytup` 写入任何内容。
- `update --dry-run` 以及 `playlist update`/`add`/`remove`/`move --dry-run` 使用只读权限（`youtube.readonly`；`update` 检查视频字幕时额外需要 `youtube.force-ssl`）获取 YouTube 当前值并计算变更前后差异，不执行任何写入。

## 机器可读的 `--json`

除 `schema`（本身直接输出原始 JSON Schema）之外的所有命令均支持 `--json`。

- 向**标准输出**写入单个带缩进的 UTF-8 JSON 对象，不会在 stdout 上混入 Spectre 表格、ANSI 标记、提示或进度条。
- 每条响应都包含 `command`（如 `"upload"`、`"update"`、`"auth status"`）和 `ok`（`true` 或 `false`）；支持 `--dry-run` 的命令还会包含 `dryRun`。
- 值为 `null` 的可选属性会被省略。令牌值、刷新令牌和客户端密钥绝不会序列化到输出中。
- 解析错误、验证错误和运行时失败都会输出经过脱敏的结构化错误封装，同时保留精确的进程退出代码。

### 示例：`ytup validate --json`

```json
{
  "command": "validate",
  "ok": true,
  "file": "/path/to/video.json",
  "issues": []
}
```

### 示例：`ytup upload --dry-run --no-input --json`

```json
{
  "command": "upload",
  "ok": true,
  "dryRun": true,
  "profile": "default",
  "alreadyUploaded": false,
  "restart": false,
  "resuming": false,
  "privacy": "unlisted",
  "visibility": "Unlisted",
  "video": {
    "path": "/path/to/demo.mp4",
    "bytes": 10485760
  },
  "metadata": {
    "title": "Building AI apps with .NET",
    "descriptionCharacters": 240,
    "descriptionLines": 8,
    "tags": ["dotnet", "ai"],
    "combinedTagLength": 9,
    "tagsMaxCombinedCharacters": 500,
    "categoryId": "28",
    "category": "28 (Science & Technology)",
    "language": "en",
    "localizations": [],
    "captions": [],
    "privacy": "unlisted",
    "visibility": "Unlisted"
  },
  "steps": [
    {
      "kind": "upload",
      "title": "Upload the video as private",
      "apiCalls": "videos.insert",
      "quotaUnits": 0,
      "scope": "youtube.upload",
      "resumes": false
    },
    {
      "kind": "publish",
      "title": "Publish as unlisted",
      "apiCalls": "videos.list, videos.update",
      "quotaUnits": 51,
      "scope": "youtube.force-ssl"
    }
  ],
  "quota": {
    "units": 51,
    "dailyLimit": 10000,
    "videoInsertCalls": 1,
    "videoInsertDailyLimit": 100
  },
  "authorization": {
    "signedIn": true,
    "requiredScopes": ["youtube.force-ssl", "youtube.upload"],
    "grantedScopes": ["email", "openid", "youtube.force-ssl"],
    "missingScopes": []
  }
}
```

### 示例：结构化错误响应

带 `--json` 的命令失败时，stdout 会输出经过脱敏的错误封装（`ok: false`），同时进程以对应的[退出代码](../reference/commands.md#退出代码)结束：

```json
{
  "command": "upload",
  "ok": false,
  "exitCode": 2,
  "error": "Title must be at most 100 characters.",
  "hint": "Run 'ytup --help' for usage.",
  "issues": [
    {
      "severity": "error",
      "field": "title",
      "message": "Title must be at most 100 characters."
    }
  ]
}
```

上传或更新过程中的运行时失败还可能填充 `videoId` 和 `step` 字段，方便脚本记录已部分上传的私享视频并安排后续续传。

## 退出代码

| 退出代码 | 含义 | 常见脚本处理 |
| --- | --- | --- |
| `0` | 执行成功，包括 `--dry-run`、“already uploaded”和“nothing to change”。 | 继续下一步。 |
| `1` | 上传、更新或 API 调用失败，或拒绝了确认提示。 | 检查 `error`/`step`/`videoId`；修复后重新运行以续传。 |
| `2` | 元数据或选项无效、缺少必填值，或在非交互环境下缺少 `--yes`/`--force`。 | 修正 `issues` 或补充显式确认标志。 |
| `3` | 需要登录或登录失败（包括“测试中”应用 7 天令牌过期）。 | 运行 `ytup auth login` 重新认证。 |
| `130` | 通过 Ctrl+C / SIGTERM 取消。 | 可安全地在之后重新运行以续传。 |

## 环境变量

- `YTUP_HOME`：覆盖 `~/.ytup` 的绝对路径（适用于隔离的 CI 工作区或测试）。
- `YTUP_PROFILE`：在当前 Shell 中覆盖已保存的当前配置文件。
- `YTUP_CLIENT_SECRET`：覆盖 OAuth `client_secret.json` 文件路径。

有关 AI 编程代理集成，参见[与 AI 代理配合使用](ai-agent-skills.md)。
