// @ts-check

/**
 * `website/src/content/docs/zh-cn/index.mdx` 使用的简体中文首页文案。
 * 各语言的文案独立存放在 `website/src/data/home/<locale>.js`，以便在
 * `.github/localization-state/<locale>.json` 中分别跟踪 SHA-256 基线。
 *
 * 行内反引号代码片段（例如 `` `--dry-run` ``）会由 `HomePage.astro` 安全解析为
 * `<code>` 元素，避免原始 HTML 注入或 SmartyPants 破折号误转换。
 */
export const homeCopy = {
  ariaIntro: '简介',
  eyebrow: 'YouTube 发布命令行工具',
  heroTitle: '直接从终端上传、更新并发布 YouTube 视频。',
  heroLead:
    '上传前按 YouTube 限制完成本地验证，先以私享状态上传并支持自动续传，一站式管理缩略图、字幕、播放列表与多语言本地化元数据，结合 `--dry-run` 和 `--json` 安全实现自动化。',
  primaryCta: '快速开始 →',
  secondaryCta: '命令与选项',
  installNotes: {
    npm: 'Node.js 22+ · 通过 `@ytup/*` 仅安装匹配当前操作系统和 CPU 的独立原生二进制文件，无需 .NET 运行时。',
    dotnet:
      '.NET 10 SDK+ · 为 Windows、macOS 和 Linux（`x64`/`arm64`）提供独立 RID 可执行包。',
    npx: '无需全局安装即可按需运行。务必使用带作用域的 `@ytup/cli`（`-y` 用于跳过 npm 的安装确认提示）。',
    dnx: '直接从 nuget.org 运行（.NET 10 SDK+）。在 `ytup` 命令与选项前保留 `--`。',
  },
  ariaCapabilities: '核心能力',
  capabilitiesKicker: '核心能力',
  features: [
    {
      num: '01',
      title: '私享优先与自动续传',
      body: '每次上传均先设为私享，依次附加缩略图、字幕和播放列表，最后才发布或定时发布；任意步骤失败均可重新运行无缝续传。',
    },
    {
      num: '02',
      title: '带前后差异预览的更新',
      body: '通过 `ytup update` 编辑已上传视频，并使用 `--dry-run` 预览元数据、本地化、字幕、播放列表与定时发布差异。',
    },
    {
      num: '03',
      title: '最小权限 OAuth 与 PKCE',
      body: '采用带 PKCE（S256）的桌面应用 OAuth 客户端、本地回环 `state` 校验、DPAPI/`0600` 存储以及可选的 `--upload-only` 范围。',
    },
    {
      num: '04',
      title: '多账号配置文件与默认值',
      body: '用具名配置文件隔离不同 Google 账号和 YouTube 频道的上传进度，并按配置文件复用 `ytup defaults`。',
    },
    {
      num: '05',
      title: '多语言本地化元数据',
      body: '编写、合并、更新并移除多语言标题与 `descriptionFile` 条目，并在 VS Code 中获得 JSON Schema 自动补全。',
    },
    {
      num: '06',
      title: 'AI 代理技能与 /llms.txt',
      body: '内置四个带安全门控的代理技能（Copilot CLI、Claude Code、Codex、Cursor、Gemini），提供机器可读的 `--json` 与托管 `/llms.txt`。',
    },
  ],
  ariaSections: '文档分区',
  sectionsKicker: '探索文档（Diátaxis）',
  routes: [
    {
      slug: 'getting-started/quickstart',
      label: '快速入门',
      title: '快速开始与 OAuth 配置',
      body: '使用 `--dry-run` 在本地预览，通过 npm 或 .NET 安装，并一次性完成 Google Cloud 桌面端 OAuth 配置。',
    },
    {
      slug: 'guides/uploading',
      label: '指南',
      title: '上传、更新与自动化',
      body: '面向实际任务的配置文件、多语言本地化、CI 脚本以及 AI 编程代理工作流。',
    },
    {
      slug: 'reference/commands',
      label: '参考',
      title: '命令、架构与配额',
      body: '完整 CLI 选项、JSON 元数据合并优先级、YouTube API 验证规则及每日配额消耗。',
    },
    {
      slug: 'architecture/overview',
      label: '架构',
      title: '安全设计与供应链',
      body: '可续传上传流水线、OAuth PKCE/DPAPI 安全模型、RID/npm 打包与可信发布机制。',
    },
  ],
};
