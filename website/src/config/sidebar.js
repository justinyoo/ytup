// @ts-check

/**
 * Diátaxis sidebar structure aligned 1:1 with docs/.
 * Korean translations are pre-populated for #24 so enabling `ko` in locales.js immediately
 * localizes sidebar navigation chrome.
 */
export const sidebar = [
  {
    label: 'Getting Started',
    translations: { ko: '시작하기' },
    items: [
      {
        label: 'Quickstart',
        translations: { ko: '빠른 시작' },
        slug: 'getting-started/quickstart',
      },
      {
        label: 'Installation',
        translations: { ko: '설치 방법' },
        slug: 'getting-started/installation',
      },
      {
        label: 'Google Cloud Setup',
        translations: { ko: 'Google Cloud 설정' },
        slug: 'getting-started/google-cloud-setup',
      },
    ],
  },
  {
    label: 'Guides',
    translations: { ko: '가이드' },
    items: [
      {
        label: 'Uploading Videos',
        translations: { ko: '동영상 업로드' },
        slug: 'guides/uploading',
      },
      {
        label: 'Updating Uploaded Videos',
        translations: { ko: '업로드된 동영상 수정' },
        slug: 'guides/updating',
      },
      {
        label: 'Profiles & Upload Defaults',
        translations: { ko: '프로필과 업로드 기본값' },
        slug: 'guides/profiles-and-defaults',
      },
      {
        label: 'Localized Titles & Descriptions',
        translations: { ko: '다국어 제목·설명 관리' },
        slug: 'guides/localizations',
      },
      {
        label: 'Scripts & Automation',
        translations: { ko: '스크립트와 자동화' },
        slug: 'guides/automation',
      },
      {
        label: 'Using with AI Agents',
        translations: { ko: 'AI 에이전트와 함께 쓰기' },
        slug: 'guides/ai-agent-skills',
      },
    ],
  },
  {
    label: 'Reference',
    translations: { ko: '레퍼런스' },
    items: [
      {
        label: 'Commands & Options',
        translations: { ko: '명령어 및 옵션' },
        slug: 'reference/commands',
      },
      {
        label: 'JSON Metadata & Schema',
        translations: { ko: 'JSON 메타데이터와 스키마' },
        slug: 'reference/metadata-schema',
      },
      {
        label: 'YouTube API Limits & Quota',
        translations: { ko: 'YouTube API 제한과 할당량' },
        slug: 'reference/limits-and-quota',
      },
    ],
  },
  {
    label: 'Architecture & Security',
    translations: { ko: '아키텍처 및 보안' },
    items: [
      {
        label: 'Architecture Overview',
        translations: { ko: '아키텍처 개요' },
        slug: 'architecture/overview',
      },
      {
        label: 'Security Design',
        translations: { ko: '보안 설계' },
        slug: 'architecture/security',
      },
      {
        label: 'Distribution & Release',
        translations: { ko: '배포 및 릴리스' },
        slug: 'architecture/distribution-and-release',
      },
    ],
  },
];
