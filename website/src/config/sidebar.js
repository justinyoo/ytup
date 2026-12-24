// @ts-check

/**
 * Diátaxis sidebar structure aligned 1:1 with docs/.
 * Translation keys MUST match the exact BCP-47 `lang` tags in `src/config/locales.js`
 * because Starlight's `pickLang()` performs an exact dictionary lookup on `lang`.
 */
export const sidebar = [
  {
    label: 'Getting Started',
    translations: {
      'es-ES': 'Primeros pasos',
      'ja-JP': 'はじめに',
      'ko-KR': '시작하기',
      'pt-BR': 'Primeiros passos',
      'zh-CN': '快速上手',
    },
    items: [
      {
        label: 'Quickstart',
        translations: {
          'es-ES': 'Inicio rápido',
          'ja-JP': 'クイックスタート',
          'ko-KR': '빠른 시작',
          'pt-BR': 'Início rápido',
          'zh-CN': '快速入门',
        },
        slug: 'getting-started/quickstart',
      },
      {
        label: 'Installation',
        translations: {
          'es-ES': 'Instalación',
          'ja-JP': 'インストール',
          'ko-KR': '설치 방법',
          'pt-BR': 'Instalação',
          'zh-CN': '安装',
        },
        slug: 'getting-started/installation',
      },
      {
        label: 'Google Cloud Setup',
        translations: {
          'es-ES': 'Configuración de Google Cloud',
          'ja-JP': 'Google Cloud の設定',
          'ko-KR': 'Google Cloud 설정',
          'pt-BR': 'Configuração do Google Cloud',
          'zh-CN': 'Google Cloud 配置',
        },
        slug: 'getting-started/google-cloud-setup',
      },
    ],
  },
  {
    label: 'Guides',
    translations: {
      'es-ES': 'Guías',
      'ja-JP': 'ガイド',
      'ko-KR': '가이드',
      'pt-BR': 'Guias',
      'zh-CN': '指南',
    },
    items: [
      {
        label: 'Uploading Videos',
        translations: {
          'es-ES': 'Subir vídeos',
          'ja-JP': '動画のアップロード',
          'ko-KR': '동영상 업로드',
          'pt-BR': 'Enviar vídeos',
          'zh-CN': '上传视频',
        },
        slug: 'guides/uploading',
      },
      {
        label: 'Updating Uploaded Videos',
        translations: {
          'es-ES': 'Actualizar vídeos subidos',
          'ja-JP': 'アップロード済み動画の更新',
          'ko-KR': '업로드된 동영상 수정',
          'pt-BR': 'Atualizar vídeos enviados',
          'zh-CN': '更新已上传的视频',
        },
        slug: 'guides/updating',
      },
      {
        label: 'Managing Playlists',
        translations: {
          'es-ES': 'Gestionar listas de reproducción',
          'ja-JP': '再生リストの管理',
          'ko-KR': '플레이리스트 관리',
          'pt-BR': 'Gerenciar playlists',
          'zh-CN': '管理播放列表',
        },
        slug: 'guides/playlists',
      },
      {
        label: 'Profiles & Upload Defaults',
        translations: {
          'es-ES': 'Perfiles y valores predeterminados',
          'ja-JP': 'プロファイルとアップロード既定値',
          'ko-KR': '프로필과 업로드 기본값',
          'pt-BR': 'Perfis e padrões de envio',
          'zh-CN': '配置文件与上传默认值',
        },
        slug: 'guides/profiles-and-defaults',
      },
      {
        label: 'Localized Titles & Descriptions',
        translations: {
          'es-ES': 'Títulos y descripciones traducidos',
          'ja-JP': '多言語タイトルと説明の管理',
          'ko-KR': '다국어 제목·설명 관리',
          'pt-BR': 'Títulos e descrições localizados',
          'zh-CN': '多语言标题与说明',
        },
        slug: 'guides/localizations',
      },
      {
        label: 'Scripts & Automation',
        translations: {
          'es-ES': 'Scripts y automatización',
          'ja-JP': 'スクリプトと自動化',
          'ko-KR': '스크립트와 자동화',
          'pt-BR': 'Scripts e automação',
          'zh-CN': '脚本与自动化',
        },
        slug: 'guides/automation',
      },
      {
        label: 'Using with AI Agents',
        translations: {
          'es-ES': 'Uso con agentes de IA',
          'ja-JP': 'AI エージェントとの連携',
          'ko-KR': 'AI 에이전트와 함께 쓰기',
          'pt-BR': 'Uso com agentes de IA',
          'zh-CN': '与 AI 代理配合使用',
        },
        slug: 'guides/ai-agent-skills',
      },
    ],
  },
  {
    label: 'Reference',
    translations: {
      'es-ES': 'Referencia',
      'ja-JP': 'リファレンス',
      'ko-KR': '레퍼런스',
      'pt-BR': 'Referência',
      'zh-CN': '参考',
    },
    items: [
      {
        label: 'Commands & Options',
        translations: {
          'es-ES': 'Comandos y opciones',
          'ja-JP': 'コマンドとオプション',
          'ko-KR': '명령어 및 옵션',
          'pt-BR': 'Comandos e opções',
          'zh-CN': '命令与选项',
        },
        slug: 'reference/commands',
      },
      {
        label: 'JSON Metadata & Schema',
        translations: {
          'es-ES': 'Metadatos JSON y esquema',
          'ja-JP': 'JSON メタデータとスキーマ',
          'ko-KR': 'JSON 메타데이터와 스키마',
          'pt-BR': 'Metadados JSON e esquema',
          'zh-CN': 'JSON 元数据与架构',
        },
        slug: 'reference/metadata-schema',
      },
      {
        label: 'YouTube API Limits & Quota',
        translations: {
          'es-ES': 'Límites y cuota de YouTube API',
          'ja-JP': 'YouTube API の制限とクォータ',
          'ko-KR': 'YouTube API 제한과 할당량',
          'pt-BR': 'Limites e cota da YouTube API',
          'zh-CN': 'YouTube API 限制与配额',
        },
        slug: 'reference/limits-and-quota',
      },
    ],
  },
  {
    label: 'Architecture & Security',
    translations: {
      'es-ES': 'Arquitectura y seguridad',
      'ja-JP': 'アーキテクチャとセキュリティ',
      'ko-KR': '아키텍처 및 보안',
      'pt-BR': 'Arquitetura e segurança',
      'zh-CN': '架构与安全',
    },
    items: [
      {
        label: 'Architecture Overview',
        translations: {
          'es-ES': 'Resumen de arquitectura',
          'ja-JP': 'アーキテクチャ概要',
          'ko-KR': '아키텍처 개요',
          'pt-BR': 'Visão geral da arquitetura',
          'zh-CN': '架构概览',
        },
        slug: 'architecture/overview',
      },
      {
        label: 'Security Design',
        translations: {
          'es-ES': 'Diseño de seguridad',
          'ja-JP': 'セキュリティ設計',
          'ko-KR': '보안 설계',
          'pt-BR': 'Design de segurança',
          'zh-CN': '安全设计',
        },
        slug: 'architecture/security',
      },
      {
        label: 'Distribution & Release',
        translations: {
          'es-ES': 'Distribución y publicación',
          'ja-JP': '配布とリリース',
          'ko-KR': '배포 및 릴리스',
          'pt-BR': 'Distribuição e lançamento',
          'zh-CN': '分发与发布',
        },
        slug: 'architecture/distribution-and-release',
      },
    ],
  },
];
