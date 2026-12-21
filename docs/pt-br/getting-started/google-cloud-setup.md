# Configuração do Google Cloud

O `ytup` envia e atualiza vídeos no seu canal do YouTube por meio do seu próprio cliente OAuth do Google. Essa é uma configuração única que leva apenas alguns minutos.

*Etapas do console do Google Cloud verificadas pela última vez em: 14 de dezembro de 2026.*

## Criar um cliente OAuth

1. No [console do Google Cloud](https://console.cloud.google.com/), crie um projeto ou selecione um existente. Não é necessário ativar o faturamento.
2. Abra a página da [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com), verifique se o seu projeto está selecionado na parte superior e clique em **Ativar** (*Enable*).
3. Abra o [Google Auth Platform](https://console.cloud.google.com/auth/overview) (a tela de consentimento OAuth), selecione **Começar** (*Get started*) e crie o aplicativo:
   - **Informações do app** (*App information*): um nome de aplicativo como `ytup` e seu e-mail como e-mail de suporte ao usuário.
   - **Público-alvo** (*Audience*): **Externo** (*External*).
   - **Informações de contato** (*Contact information*): seu e-mail.

   Concorde com a Política de Dados do Usuário dos Serviços de API do Google e selecione **Criar** (*Create*). Você não precisa adicionar escopos na página **Acesso a dados** (*Data access*) — o `ytup` solicita apenas o necessário no momento do login.
4. Na página [Público-alvo](https://console.cloud.google.com/auth/audience) (*Audience*), mantenha o status de publicação em **Teste** (*Testing*) e não selecione **Publicar aplicativo** (*Publish app*). Em **Usuários de teste** (*Test users*), selecione **Adicionar usuários** (*Add users*) e adicione a conta do Google proprietária do canal (e quaisquer outras contas do Google que você queira usar como perfis).
5. Na página [Clientes](https://console.cloud.google.com/auth/clients) (*Clients*), selecione **Criar cliente** (*Create client*), escolha **App para computador** (*Desktop app*) como tipo de aplicativo, informe um nome e selecione **Criar** (*Create*).

   **Selecione Fazer download do JSON (*Download JSON*) na caixa de diálogo que será aberta.** O Google exibe o segredo do cliente somente na criação, portanto não é possível baixar o arquivo depois. Se fechar a caixa de diálogo antes, exclua o cliente e crie um novo.

> **Observação:** Permanecer em **Teste** (*Testing*) restringe o login aos usuários de teste listados e evita a verificação OAuth do Google para escopos sensíveis do YouTube (`youtube.upload`, `youtube.readonly`, `youtube.force-ssl`). Para um aplicativo Externo em Teste, o Google expira os refresh tokens após **7 dias** (execute `ytup auth login` novamente quando solicitado). Para evitar a expiração de 7 dias, use o público-alvo **Interno** (*Internal*, apenas para contas do Google Workspace) ou selecione **Publicar aplicativo** sem verificação (abaixo de 100 usuários) — os refresh tokens deixam de expirar a cada 7 dias, embora qualquer conta do Google com seu arquivo de cliente possa tentar fazer login e o aviso de aplicativo não verificado continue aparecendo.

## Instalar o segredo do cliente

Instale o arquivo JSON baixado com `ytup auth init`:

```bash
ytup auth init
```

O `ytup` encontra o arquivo `client_secret*.json` mais recente na sua pasta Downloads e solicita confirmação. Ele verifica se o arquivo pertence a um cliente de **App para computador**, salva-o em `~/.ytup/client_secret.json` (`%USERPROFILE%/.ytup/client_secret.json` no Windows) e exclui o download. No macOS e no Linux, somente você tem permissão de leitura no arquivo e na pasta (`0600` e `0700`).

- **Instalar um arquivo específico**: passe `ytup auth init path/to/client_secret.json`. Adicione `--keep` para manter o arquivo baixado ou `--dry-run` para visualizar uma prévia do que seria alterado.
- **Corrigir permissões em um arquivo copiado manualmente**: execute `ytup auth init` sem argumento de arquivo. `ytup auth status` avisa quando outros usuários podem ler o arquivo.
- **Caminhos personalizados**: passe `--client-secret <path>` ou defina `YTUP_CLIENT_SECRET` para manter o arquivo de cliente em outro local, ou defina `YTUP_HOME` com um caminho absoluto para mover toda a pasta de configurações.
- **Substituir um cliente existente**: instalar um client ID diferente pede confirmação (ou passe `--force`) e exclui os logins locais afetados, que o novo cliente não consegue renovar. Rotacionar o segredo para o mesmo client ID preserva os logins existentes.

## Fazer login

Faça login e verifique a conta do Google e o canal do YouTube conectados:

```bash
ytup auth login
ytup auth status
```

- No seu primeiro login sem `--profile`, o `ytup` solicita um nome de perfil (padrão: `default`) e o define como perfil ativo.
- O navegador abre o login do Google (se nenhum navegador abrir, o `ytup` exibe a URL para que você possa abri-la manualmente). O Google exibe um aviso informando que não verificou o aplicativo — isso é esperado para o seu próprio app em Teste; selecione **Continuar** (*Continue*).
- Se a sua conta do Google gerenciar vários canais (como uma Conta de marca), o Google pergunta qual canal autorizar; escolha o canal correspondente a esse perfil.
- Por padrão, o `ytup` solicita `youtube.force-ssl` (*Ver, editar e excluir permanentemente seus vídeos, classificações, comentários e legendas do YouTube*) junto com `openid` e `email`. Isso cobre envios, `ytup update`, miniaturas, exibição do canal, legendas, playlists e publicação ou agendamento.
- Para limitar as permissões a envios privados e miniaturas (além de `update --dry-run` somente leitura sem legendas), execute `ytup auth login --upload-only`, que solicita `youtube.upload`, `youtube.readonly`, `openid` e `email`. Mantenha as caixas de consentimento marcadas.
- Confirme a configuração com `ytup auth status`: **OAuth client** exibe `Desktop app client`, **Signed in** exibe `yes`, e **Account** e **Channel** mostram sua conta e seu canal autenticados.

## Múltiplas contas e canais

Um único projeto do Google Cloud e o arquivo compartilhado `~/.ytup/client_secret.json` funcionam para todos os seus perfis por padrão:

1. Na página [Público-alvo](https://console.cloud.google.com/auth/audience), adicione cada conta do Google adicional em **Usuários de teste** (pule esta etapa se o canal extra for uma Conta de marca vinculada a uma conta do Google que você já adicionou).
2. Faça login com um nome de perfil (em kebab-case) e escolha o canal desse perfil na tela de consentimento do Google:

   ```bash
   ytup auth login --profile work --switch
   ytup auth list
   ```

Consulte [Perfis e padrões de envio](../guides/profiles-and-defaults.md) para regras de nomenclatura, alternância de perfis e padrões de envio por perfil.

### Cliente OAuth opcional por perfil

A cota da YouTube Data API é contabilizada por projeto do Google Cloud (por padrão, 10.000 unidades por dia mais 100 chamadas `videos.insert` por dia). Se um perfil precisar de projeto ou cota próprios no Google Cloud, baixe o JSON OAuth de App para computador desse projeto e instale-o apenas para esse perfil:

```bash
ytup auth init path/to/work_client_secret.json --profile work
ytup auth login --profile work
```

O `ytup` armazena o arquivo em `~/.ytup/profiles/work/client_secret.json` (`0600` no macOS e no Linux) e o usa somente para `work`; os demais perfis continuam usando o `~/.ytup/client_secret.json` compartilhado. Substituir o cliente compartilhado exclui os logins locais apenas dos perfis que usam o cliente compartilhado, e substituir o cliente próprio de um perfil exclui apenas o login local desse perfil.

## Usar o ytup em outro computador

Copie apenas `client_secret.json` (e quaisquer arquivos `profiles/<name>/client_secret.json` por perfil) para o outro computador, instale-os com `ytup auth init <file>` (ou `--profile <name>`) e execute `ytup auth login`. Não copie a pasta `tokens`: cada computador deve ter seu próprio login e, no Windows, os tokens só podem ser descriptografados pela sua conta no computador que os criou.

## Solução de problemas

<details>
<summary>Acesso bloqueado durante o login (a conta não é usuário de teste)</summary>

Enquanto um aplicativo Externo estiver em **Teste**, apenas os usuários de teste listados podem fazer login. Abra a página [Público-alvo](https://console.cloud.google.com/auth/audience), adicione a conta do Google proprietária do canal em **Usuários de teste** e execute `ytup auth login` novamente.

</details>

<details>
<summary>Login expirado após 7 dias (<code>invalid_grant</code>)</summary>

Enquanto um aplicativo Externo estiver em **Teste**, o Google expira os refresh tokens após 7 dias. Execute `ytup auth login` (com `--profile <name>` ou `--upload-only`, se necessário) para fazer login novamente.

</details>

<details>
<summary>Aviso "O Google não verificou este app"</summary>

Comportamento esperado para o seu próprio app OAuth em **Teste**. Selecione **Continuar** para prosseguir com o login.

</details>

<details>
<summary>Permissão ausente após o login</summary>

A tela de consentimento do Google permite desmarcar permissões individuais. Se o `ytup` informar que uma permissão não foi concedida, faça login novamente (`ytup auth login`) e mantenha as caixas solicitadas marcadas.

</details>

<details>
<summary>Cliente de Aplicativo da Web rejeitado</summary>

O `ytup` exige um cliente **App para computador** (*Desktop app*) e rejeita arquivos de **Aplicativo da Web** (*Web application*). Na página [Clientes](https://console.cloud.google.com/auth/clients), crie um cliente **App para computador** e instale o JSON com `ytup auth init <file>`.

</details>

<details>
<summary>Fechei a caixa de diálogo do cliente antes de clicar em Fazer download do JSON</summary>

O Google exibe o segredo do cliente apenas uma vez. Exclua o cliente na página [Clientes](https://console.cloud.google.com/auth/clients), crie um novo cliente **App para computador** e selecione **Fazer download do JSON** na caixa de diálogo que for aberta.

</details>

<details>
<summary>Aviso de que outros usuários podem ler <code>client_secret.json</code> (macOS e Linux)</summary>

Execute `ytup auth init` (ou `ytup auth init --profile <name>` para um cliente por perfil) sem argumento de arquivo para corrigir as permissões no arquivo instalado e nas pastas, ou execute `chmod 600 <path>` se você mantiver o arquivo em outro local via `--client-secret` ou `YTUP_CLIENT_SECRET`.

</details>

<details>
<summary>Perfil errado usado apesar de <code>ytup auth switch</code></summary>

`YTUP_PROFILE` no seu shell sobrescreve o perfil ativo salvo em `config.json`. Execute `ytup auth list` ou `ytup auth status` para verificar se há uma substituição ativa por variável de ambiente e, em seguida, remova ou atualize `YTUP_PROFILE`.

</details>

<details>
<summary>Arquivo <code>client_secret.json</code> instalado ignorado</summary>

`YTUP_CLIENT_SECRET` no seu shell sobrescreve tanto os arquivos de cliente por perfil quanto o arquivo compartilhado instalado. Execute `ytup auth status` para verificar a origem resolvida e remova `YTUP_CLIENT_SECRET` se quiser usar o arquivo instalado.

</details>

## Revogar acesso

Escolha o nível de limpeza necessário — desde sair de um único perfil até remover todo o estado local do `ytup`:

| Escopo | Ação | Removido | Mantido |
| --- | --- | --- | --- |
| Perfil ativo ou nomeado | `ytup auth logout [--profile <name>]` | Concessão OAuth do Google + token do perfil | Padrões de envio, progresso, cliente OAuth |
| Todos os perfis conectados | `ytup auth logout --all` | Concessões do Google + todos os tokens de perfis | Padrões de envio, progresso, cliente OAuth |
| Remover perfil permanentemente | `ytup auth remove --profile <name>` | Concessão, token, padrões, progresso, cliente do perfil | Outros perfis, cliente OAuth compartilhado |
| Revogar na conta do Google | [myaccount.google.com/connections](https://myaccount.google.com/connections) | Autorização do app no lado do Google | Arquivos locais em `~/.ytup` |
| Redefinição local completa | Excluir `~/.ytup` (`%USERPROFILE%/.ytup` no Windows) | Todos os tokens locais, perfis, padrões e arquivos de cliente | Vídeos já enviados ao YouTube |

```bash
# Encerre a sessão do perfil ativo (ou de um perfil específico)
ytup auth logout
ytup auth logout --profile work

# Encerre a sessão de todos os perfis conectados de uma vez
ytup auth logout --all

# Remova permanentemente um perfil e sua pasta local
ytup auth remove --profile work
```

Adicione `--dry-run` para visualizar uma prévia de qualquer comando `logout` ou `remove` sem alterar nada, ou passe `--no-revoke` com `auth logout` ou `auth remove` para excluir os arquivos locais sem contatar o Google.

> **Atenção:** Excluir `~/.ytup` (`%USERPROFILE%/.ytup` no Windows) remove permanentemente todos os tokens locais, perfis, padrões de envio, progresso de retomada salvo e arquivos `client_secret.json` instalados. Para também revogar a concessão OAuth no lado do Google caso tenha excluído os tokens locais primeiro, remova o aplicativo em [myaccount.google.com/connections](https://myaccount.google.com/connections).
