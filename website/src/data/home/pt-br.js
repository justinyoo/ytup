// @ts-check

/**
 * Textos da página inicial em português do Brasil consumidos por `website/src/content/docs/pt-br/index.mdx`.
 * Os trechos inline entre crases (por exemplo, `` `--dry-run` ``) são convertidos com segurança em
 * elementos `<code>` por `HomePage.astro`, sem injeção de HTML bruto nem alteração de hifens duplos.
 */
export const homeCopy = {
  ariaIntro: 'Introdução',
  eyebrow: 'CLI para publicação no YouTube',
  heroTitle: 'Envie, atualize e publique vídeos no YouTube pelo terminal.',
  heroLead:
    'Valide primeiro contra os limites do YouTube, envie como privado com retomada automática e gerencie miniaturas, legendas, playlists e localizações multilíngues. Automatize com segurança usando `--dry-run` e `--json`.',
  primaryCta: 'Primeiros passos →',
  secondaryCta: 'Comandos e opções',
  installNotes: {
    npm: 'Node.js 22+ · Instala apenas o binário nativo autocontido para seu SO/CPU via `@ytup/*`. Não requer o runtime do .NET.',
    dotnet:
      'SDK do .NET 10+ · Pacotes RID autocontidos para Windows, macOS e Linux (`x64`/`arm64`).',
    npx: 'Execute sob demanda sem instalar globalmente. Use sempre o pacote com escopo `@ytup/cli` (`-y` ignora o prompt de instalação do npm).',
    dnx: 'Execute diretamente do nuget.org (SDK do .NET 10+). Mantenha `--` antes dos comandos e flags do `ytup`.',
  },
  ariaCapabilities: 'Recursos principais',
  capabilitiesKicker: 'Recursos principais',
  features: [
    {
      num: '01',
      title: 'Privado primeiro e retomada automática',
      body: 'Envia todo vídeo como privado primeiro, aplica miniatura, legendas e playlist e só então publica ou agenda. Executar novamente retoma sem atrito se alguma etapa falhar.',
    },
    {
      num: '02',
      title: 'Atualize com diff antes/depois',
      body: 'Edita vídeos enviados com `ytup update` e exibe prévias de diffs de metadados, localizações, legendas, playlists e agendamentos com `--dry-run`.',
    },
    {
      num: '03',
      title: 'OAuth de menor privilégio e PKCE',
      body: 'Usa um cliente OAuth de App para computador com PKCE (S256), validação de `state` em loopback, armazenamento DPAPI/`0600` e escopo `--upload-only` opcional.',
    },
    {
      num: '04',
      title: 'Perfis multiconta e padrões',
      body: 'Separa contas do Google e canais do YouTube em perfis nomeados com progresso isolado e `ytup defaults` reutilizáveis por perfil.',
    },
    {
      num: '05',
      title: 'Localizações multilíngues',
      body: 'Cria, mescla, atualiza e remove títulos localizados e entradas `descriptionFile` com preenchimento automático de JSON Schema no VS Code.',
    },
    {
      num: '06',
      title: 'Skills de agentes de IA e /llms.txt',
      body: 'Inclui quatro Agent Skills com barreiras de segurança (Copilot CLI, Claude Code, Codex, Cursor, Gemini), além de `--json` legível por máquina e `/llms.txt` hospedado.',
    },
  ],
  ariaSections: 'Seções da documentação',
  sectionsKicker: 'Explore a documentação (Diátaxis)',
  routes: [
    {
      slug: 'getting-started/quickstart',
      label: 'Primeiros passos',
      title: 'Início rápido e OAuth',
      body: 'Visualize uma prévia localmente com `--dry-run`, instale via npm ou .NET e configure o OAuth de App para computador no Google Cloud uma única vez.',
    },
    {
      slug: 'guides/uploading',
      label: 'Guias',
      title: 'Enviar, atualizar e automatizar',
      body: 'Fluxos orientados a tarefas para perfis, localizações multilíngues, scripts de CI e agentes de programação com IA.',
    },
    {
      slug: 'reference/commands',
      label: 'Referência',
      title: 'Comandos, esquema e cota',
      body: 'Flags completas da CLI, precedência de metadados JSON, regras de validação da API do YouTube e custos diários de cota.',
    },
    {
      slug: 'architecture/overview',
      label: 'Arquitetura',
      title: 'Segurança e cadeia de suprimentos',
      body: 'Pipeline de envio retomável, modelo de segurança OAuth PKCE/DPAPI, empacotamento RID/npm e Trusted Publishing.',
    },
  ],
};
