# Uso com agentes de IA

Instale e use as quatro [skills de agentes de IA do `ytup`](../../../skills/README.pt-br.md) (`ytup-setup`, `ytup-prepare`, `ytup-upload` e `ytup-update`) com a CLI padrão de skills ou com o fluxo nativo de marketplace, plugins ou extensões do seu agente. Escolha apenas um método de instalação por agente para evitar instalações duplicadas de skills.

> **Observação:** As skills invocam a CLI `ytup` (`ytup`, `npx -y @ytup/cli` ou `dnx ytup --`). Você pode instalar o `ytup` globalmente com `npm install --global @ytup/cli` (Node.js 22+) ou `dotnet tool install --global ytup` (SDK do .NET 10+), ou deixar que as skills o executem sob demanda.

## Skills disponíveis e fluxo de trabalho

As quatro skills dividem o ciclo de publicação no YouTube em etapas focadas com barreiras de segurança (`ytup-setup` → `ytup-prepare` → `ytup-upload` → `ytup-update`):

| Skill | Fluxo de trabalho | Barreira de segurança |
| --- | --- | --- |
| [`ytup-setup`](../../../skills/ytup-setup/README.pt-br.md) | Detecta ou instala o `ytup`, orienta a configuração de OAuth de App para computador no Google Cloud, gerencia perfis e `ytup defaults` e resolve problemas de autenticação ou avisos de permissão. | Transfere o login no navegador para o usuário; nunca lê nem imprime `~/.ytup`; exibe prévias de alterações com `--dry-run --json`. |
| [`ytup-prepare`](../../../skills/ytup-prepare/README.pt-br.md) | Elabora e valida `video.json`, `description*.md`, capítulos, tags, legendas e `localizations` multilíngues a partir de roteiros, anotações ou legendas `.srt`/`.vtt`. | Somente local, consumo zero de cota da API do YouTube. |
| [`ytup-upload`](../../../skills/ytup-upload/README.pt-br.md) | Verifica o perfil e o canal de destino, mostra a prévia de etapas/escopos/cota e envia, agenda, retoma ou reinicia um vídeo. | Exige aprovação explícita do usuário em `upload --dry-run --no-input --json` antes de executar com `--yes`. |
| [`ytup-update`](../../../skills/ytup-update/README.pt-br.md) | Inspeciona um vídeo enviado, mostra a prévia do diff antes/depois e o custo de cota e atualiza metadados, localizações, miniatura, legendas, playlists ou visibilidade. | Exige aprovação explícita do usuário em `update --dry-run --no-input --json` antes de executar com `--yes`. |

Consulte [`skills/README.pt-br.md`](../../../skills/README.pt-br.md) e a [visão geral do repositório](../../../README.pt-br.md#skills-de-agentes-de-ia) para ver a estrutura de diretórios e os comandos locais de validação de skills.

## Instalar com a CLI de skills

A partir do projeto em que você deseja usar estas skills, execute o [instalador padrão de skills](https://github.com/vercel-labs/skills). Node.js e npm são necessários; `npx` executa o instalador sob demanda.

Para o GitHub Copilot:

```sh
npx skills add justinyoo/ytup --skill '*' --agent github-copilot
```

Esse comando instala no projeto atual por padrão. Adicione `-g` para uma instalação no nível do usuário válida para todos os projetos, ou substitua `'*'` por um nome de skill específico, como `ytup-prepare`.

Para outros agentes de programação, use o mesmo comando com o identificador `--agent` correspondente da [lista de agentes suportados](https://github.com/vercel-labs/skills/blob/main/README.md#supported-agents) do instalador.

### Usar um clone local

Para instalar as skills a partir de um clone local em vez do repositório remoto, execute na raiz do repositório:

```sh
npx skills add . --skill '*' --agent github-copilot
```

A mesma seleção de `--agent` aplica-se às instalações locais. Faça alterações sempre em `skills/`, nunca em cópias gerenciadas pelo instalador. Apenas clonar o repositório não instala as skills para um agente.

## Instalar por meio de marketplaces e plugins

O identificador de plugin/extensão da coleção é **`ytup`**. O identificador do seu marketplace também é **`ytup`**. O marketplace do Copilot oferece adicionalmente cada skill como um plugin individual com o nome da skill (`ytup-setup`, `ytup-prepare`, `ytup-upload`, `ytup-update`); a CLI de skills também permite selecionar skills individuais.

Use uma versão atual do agente com o suporte de plugins correspondente e revise os avisos de confiança. Políticas organizacionais podem restringir marketplaces personalizados ou plugins locais. Os manifestos deste repositório definem suas próprias origens de distribuição e não implicam listagem no marketplace público de nenhum fornecedor.

### GitHub Copilot CLI

Instale a coleção completa diretamente do GitHub:

```sh
copilot plugin install justinyoo/ytup
```

Como alternativa, registre este repositório como marketplace, navegue por ele e instale a coleção:

```sh
copilot plugin marketplace add justinyoo/ytup
copilot plugin marketplace browse ytup
copilot plugin install ytup@ytup
```

Para instalar skills individuais em vez da coleção completa, use o marketplace registrado:

```sh
copilot plugin marketplace browse ytup
copilot plugin install <skill-name>@ytup
```

Substitua `<skill-name>` por um dos nomes listados: `ytup-setup`, `ytup-prepare`, `ytup-upload` ou `ytup-update`. Cada `skills/<skill-name>/plugin.json` aponta para o `SKILL.md` daquele diretório. Escolha a coleção completa `ytup@ytup` ou plugins individuais para evitar instalações duplicadas.

Use `copilot plugin list` para inspecionar os plugins instalados. Esses são comandos de terminal; dentro de uma sessão interativa do Copilot CLI, os comandos equivalentes começam com `/plugin`. Consulte o [guia de instalação de plugins do Copilot](https://docs.github.com/en/copilot/how-tos/copilot-cli/customize-copilot/plugins-finding-installing).

### Claude Code CLI

Dentro de uma sessão interativa do Claude Code, adicione o marketplace e instale o plugin da coleção:

```text
/plugin marketplace add justinyoo/ytup
/plugin install ytup@ytup
```

Abra `/plugin` para revisar o plugin instalado e seu escopo. Siga qualquer instrução de recarregamento exibida pelo instalador ou inicie uma nova sessão. As skills do plugin usam namespace. Por exemplo:

```text
/ytup:ytup-prepare Crie video.json e description.md a partir de en.srt para talk.mp4.
```

O marketplace é definido em [`.claude-plugin/marketplace.json`](../../../.claude-plugin/marketplace.json). Consulte o [guia de instalação de marketplace do Claude Code](https://code.claude.com/docs/en/discover-plugins).

### Codex CLI e ChatGPT desktop

Registre o marketplace do repositório pelo terminal:

```sh
codex plugin marketplace add justinyoo/ytup
codex plugin marketplace list
```

Em uma sessão interativa do Codex CLI, execute `/plugins`, selecione o marketplace **ytup YouTube Skills** e instale **ytup**. Inicie uma nova sessão para usar as skills incluídas.

Para um clone local aberto no Codex pelo aplicativo ChatGPT desktop, [`.agents/plugins/marketplace.json`](../../../.agents/plugins/marketplace.json) fornece o marketplace no escopo do repositório. Reinicie o aplicativo após adicionar ou alterar o marketplace local e, em seguida, selecione-o em **Plugins** e instale a coleção. A disponibilidade de marketplaces de repositório/pessoais depende da superfície e da política do workspace; isso é separado do diretório público de plugins.

Consulte a [referência de configuração de marketplace](https://developers.openai.com/plugins/build/plugins#add-a-marketplace-from-the-cli) e o [guia de instalação de plugins](https://learn.chatgpt.com/docs/plugins) da OpenAI. Plugins nativos não estão disponíveis na extensão Codex para IDE; use o instalador de skills para esse fluxo.

### Cursor

O Cursor oferece suporte ao [manifesto de Agent Plugin](../../../plugin.json) na raiz do repositório e ao [`.cursor-plugin/marketplace.json`](../../../.cursor-plugin/marketplace.json). O fluxo nativo documentado de marketplace utiliza a interface:

1. Em um plano Teams ou Enterprise, abra **Dashboard > Plugins > Team Marketplaces > Add Marketplace** e escolha **Import from Repo**.
2. Informe `https://github.com/justinyoo/ytup`, revise **ytup** e configure o acesso ao marketplace. Planos Enterprise podem exigir um administrador.
3. No Cursor, abra **Customize**, encontre **ytup** no marketplace da equipe e selecione **Install**.

Para uso local sem um marketplace de equipe, coloque os arquivos de plugin do repositório em `<home>/.cursor/plugins/local/ytup/`, mantendo `plugin.json` e `skills/` na raiz desse diretório. Reinicie o Cursor ou execute **Developer: Reload Window** e inspecione **Customize**. Isso requer que importações de plugins locais sejam permitidas pela sua organização. A CLI de skills é outra opção quando plugins locais ou de equipe não estiverem disponíveis.

Consulte o [guia de plugins e marketplaces do Cursor](https://cursor.com/docs/plugins).

### Gemini CLI

O Gemini empacota a coleção como uma extensão usando [`gemini-extension.json`](../../../gemini-extension.json). Em um terminal, com o Git disponível:

```sh
gemini extensions install https://github.com/justinyoo/ytup
```

Reinicie o Gemini CLI após a instalação e use `/extensions list` na sessão interativa para inspecionar **ytup**. Comandos de gerenciamento de extensões como `gemini extensions install` rodam no terminal, não dentro da sessão interativa. Consulte a [referência de extensões do Gemini CLI](https://geminicli.com/docs/extensions/reference/).

### Testar plugins nativos a partir de um clone local

No Copilot CLI, Claude Code e Codex, substitua `justinyoo/ytup` por `.` no comando **marketplace add** estando na raiz deste repositório e conclua a instalação pelo mesmo fluxo de marketplace. No Gemini, use `gemini extensions install .`. O fluxo de diretório local de plugins do Cursor está descrito acima.

## Documentação legível por máquina (`/llms.txt`)

Ao trabalhar com um agente de IA ou LLM que não tenha as skills do `ytup` instaladas, você pode apontá-lo diretamente para os endpoints [`llmstxt.org`](https://llmstxt.org/) hospedados junto com o site da documentação:

- **`https://justinyoo.github.io/ytup/llms.txt`** — índice estruturado dos conjuntos de documentação e a URL hospedada do JSON Schema
- **`https://justinyoo.github.io/ytup/llms-full.txt`** — documentação completa do `ytup` combinada em um único arquivo Markdown de contexto
- **`https://justinyoo.github.io/ytup/llms-small.txt`** — documentação resumida para janelas de contexto menores
- **`https://justinyoo.github.io/ytup/schemas/ytup.schema.json`** — JSON Schema hospedado para criação e validação de `video.json`
