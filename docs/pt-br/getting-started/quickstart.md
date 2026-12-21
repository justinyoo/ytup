# Início rápido

Visualize uma prévia do plano de envio localmente sem fazer login, conecte seu próprio cliente OAuth do Google e envie ou edite seu primeiro vídeo no YouTube pelo terminal.

## 1. Instale o `ytup`

Escolha npm (Node.js 22+, sem necessidade do runtime do .NET) ou a ferramenta global do .NET (SDK do .NET 10+):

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

Consulte [Instalação](installation.md) para ver outras opções de configuração, detalhes por plataforma e compilação a partir do código-fonte.

## 2. Visualize uma prévia do envio sem fazer login

Valide seus metadados e inspecione o plano de envio, as permissões necessárias e a estimativa de cota sem criar um projeto no Google Cloud nem gravar nada em `~/.ytup`.

A partir de um clone local do repositório:

```bash
ytup upload --meta samples/video.json --dry-run
```

Ou com o seu próprio arquivo de vídeo:

```bash
ytup upload \
  --video my-video.mp4 \
  --title "My video" \
  --dry-run
```

`upload --dry-run` valida tudo localmente, exibe as etapas planejadas, encerra com código `0` e nunca acessa o YouTube nem grava em `~/.ytup`.

## 3. Configure o OAuth do Google Cloud uma única vez

Crie um cliente OAuth do tipo **App para computador** (*Desktop app*) no seu projeto do Google Cloud e baixe o arquivo JSON seguindo [Configuração do Google Cloud](google-cloud-setup.md); em seguida, instale-o e faça login:

```bash
ytup auth init
ytup auth login
ytup auth status
```

`ytup auth init` localiza o arquivo `client_secret*.json` mais recente na pasta Downloads, instala-o em `~/.ytup/client_secret.json` com permissões exclusivas para o proprietário e exclui o arquivo baixado. `ytup auth login` abre o navegador, solicita um nome de perfil (padrão: `default`) e realiza o login.

## 4. Envie seu primeiro vídeo

Execute `ytup upload` apenas com um arquivo de vídeo e responda aos prompts interativos:

```bash
ytup upload --video my-video.mp4
```

O `ytup` valida as entradas, exibe um resumo com o perfil de destino, conta, canal, etapas e cota e solicita confirmação. Ele envia o vídeo como **privado**, anexa miniatura, legendas e playlist e somente então define a visibilidade final ou o agendamento. Se qualquer etapa falhar, o vídeo permanece privado e executar o mesmo comando novamente retoma de onde parou.

> **Observação:** Executar o exemplo do repositório (`samples/video.json`) em um canal do YouTube não verificado interrompe o processo na etapa da miniatura personalizada (miniaturas personalizadas exigem um [canal verificado](https://www.youtube.com/verify)) e mantém o vídeo privado.

Para conduzir envios a partir de um arquivo JSON validado por esquema em vez de prompts:

```bash
ytup schema --output ytup.schema.json
ytup validate video.json
ytup upload --video my-video.mp4 --meta video.json --dry-run
ytup upload --video my-video.mp4 --meta video.json
```

## 5. Visualize uma prévia de edição em um vídeo enviado

Depois que um vídeo for enviado, visualize uma prévia das alterações de metadados, localizações, miniatura, legendas, playlists ou visibilidade antes de aplicá-las:

```bash
ytup update \
  --video-id https://youtu.be/<video-id> \
  --title "Updated title" \
  --dry-run
```

Diferentemente de `upload --dry-run`, `update --dry-run` faz login com permissão de leitura (`youtube.readonly`) para buscar os valores atuais do vídeo no YouTube e exibir um diff antes/depois.

## Próximos passos

- Siga [Enviar vídeos](../guides/uploading.md) e [Atualizar vídeos enviados](../guides/updating.md) para ver os fluxos completos.
- Configure vários canais e ajustes reutilizáveis em [Perfis e padrões de envio](../guides/profiles-and-defaults.md).
- Automatize envios em scripts ou CI com [Scripts e automação](../guides/automation.md), ou conecte agentes de programação por meio de [Uso com agentes de IA](../guides/ai-agent-skills.md).
