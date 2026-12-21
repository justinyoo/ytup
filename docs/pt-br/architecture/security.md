# Design de segurança

Arquitetura de segurança do `ytup`, abrangendo OAuth PKCE e verificação de `state`, escopos de menor privilégio, armazenamento protegido de tokens e estado, ocultação de segredos e `InputFileGuard`.

Este design aborda especificamente problemas de segurança identificados em revisões de CLIs de envio ao YouTube comparáveis, como `porjo/youtubeuploader` e `eat-pray-ai/yutu`.

## OAuth

- **PKCE e renovação offline**: utiliza `PkceGoogleAuthorizationCodeFlow` de `Google.Apis.Auth` com PKCE (`S256`), `access_type=offline`, `prompt=consent` (para garantir a emissão confiável de um refresh token) e `include_granted_scopes=true` para autorização incremental.
- **Redirecionamento somente em loopback**: vincula a URI de redirecionamento literal `http://127.0.0.1:<port>/authorize/` (`LocalServerCodeReceiver` com `CallbackUriChooserStrategy.ForceLoopbackIp`). Verificado no Windows que o `HttpListener` (`http.sys`) escuta apenas em `127.0.0.1` e recusa conexões da LAN; no macOS e no Linux o listener gerenciado vincula o endereço literal de loopback.
- **Verificação explícita de `state`**: o fluxo de aplicativo instalado do `Google.Apis.Auth` não define nem verifica `state`. O `ytup` encapsula o receptor de código, gera um `state` criptograficamente aleatório de 256 bits via `RandomNumberGenerator` e rejeita callbacks cujo `state` não corresponda usando comparação em tempo constante.
- **Espera limitada e cancelamento**: o login no navegador aguarda 5 minutos por padrão (`--timeout` aceita de 10 a 3.600 segundos) e respeita cancelamento por Ctrl+C.
- **Exigência de cliente de App para computador**: requer um JSON de cliente OAuth **App para computador** (*Desktop app*) do Google e rejeita arquivos de cliente **Aplicativo da Web** (*Web application*).
- **Fallback manual no navegador**: exibe a URL de autorização (que não contém nenhum segredo) para que você possa abri-la manualmente quando o lançamento automático do navegador não estiver disponível.

## Menor privilégio

- **Login padrão (`ytup auth login`)**: solicita `https://www.googleapis.com/auth/youtube.force-ssl` além dos escopos OIDC de identidade da conta (`openid` e `https://www.googleapis.com/auth/userinfo.email`). Esse único escopo do YouTube cobre envio, edição com `ytup update`, definição de miniaturas, leitura da identidade do canal (`channels.list`, 1 unidade), gerenciamento de legendas e playlists e publicação ou agendamento — evitando uma caixa redundante de `youtube.readonly`. O e-mail da conta é extraído localmente do `id_token`, sem chamada de rede adicional.
- **Escopo restrito opcional (`ytup auth login --upload-only`)**: solicita `https://www.googleapis.com/auth/youtube.upload` mais identificação somente leitura da conta e do canal (`https://www.googleapis.com/auth/youtube.readonly`, `openid`, `email`), suficiente para envios privados, miniaturas personalizadas e `update --dry-run` (sem inspeção de legendas).
- **Rastreamento de escopos por etapa**: `upload` e `update` rastreiam os escopos exatos por etapa (`youtube.readonly` para leituras, `youtube.upload` para `videos.insert` e `thumbnails.set`, `youtube.force-ssl` para `videos.update`, legendas e playlists) e tratam `youtube.force-ssl` como satisfazendo tanto `youtube.upload` quanto `youtube.readonly`. Tokens restritos de `--upload-only` e tokens legados `youtube.upload` continuam funcionando para envios privados e elevam permissões de forma incremental apenas quando uma etapa exige escopos mais amplos.
- **Escopos amplos nunca são solicitados**: o `ytup` nunca solicita `youtube` nem `youtubepartner`.
- **Verificação das caixas de consentimento**: como a tela de consentimento do Google permite desmarcar escopos individuais, o `ytup` verifica os escopos concedidos após o login e falha de forma clara se um escopo obrigatório estiver ausente (escopos opcionais de identidade degradam de forma controlada com um aviso).
- **Segurança no modo não interativo**: no modo `--no-input` (ou sem TTY), o `ytup` nunca abre o navegador e falha com código de saída `3`.

## Armazenamento de tokens e estado

- **Pasta de configurações única entre plataformas**: tudo fica em `~/.ytup` (`%USERPROFILE%/.ytup` no Windows, `$HOME/.ytup` no macOS e no Linux) em vez de caminhos divergentes por sistema operacional como `%APPDATA%`/`XDG_CONFIG_HOME`, mantendo documentação e scripts uniformes. Sobrescreva com um caminho absoluto em `YTUP_HOME`.
- **Tokens protegidos**: armazenados por meio de um `IDataStore` personalizado em `tokens/`, indexados pelo nome normalizado do perfil (`default` para logins anteriores a perfis, sem migração). Criptografados com DPAPI do Windows (`CurrentUser`, com entropia derivada de `AppName`) no Windows e gravados de forma atômica (arquivo temporário + renomeação) com modo `0600` em um diretório `0700` no macOS e no Linux. Nada é gravado no diretório de trabalho atual e o `FileDataStore` padrão do Google nunca é utilizado.
- **Configuração de perfis e padrões**: `~/.ytup/config.json` (perfil ativo) e `~/.ytup/profiles/<name>/profile.json` (identidade em cache e padrões de envio) são gravados de forma atômica com `0600` em diretórios `0700` no Unix. Operações de leitura nunca criam arquivos nem diretórios.
- **Arquivos de cliente OAuth (`client_secret.json`)**:
  - Padrão compartilhado: `~/.ytup/client_secret.json`; substituição opcional por perfil: `~/.ytup/profiles/<name>/client_secret.json`.
  - Precedência de resolução: `--client-secret` > `YTUP_CLIENT_SECRET` > arquivo por perfil > arquivo compartilhado.
  - `ytup auth init` lê o JSON baixado uma vez (limitado a 64 KB), valida se é um cliente de App para computador, grava os bytes atomicamente (arquivo temporário `0600` + renomeação) e exclui o download, a menos que `--keep` seja informado. Sem argumento de arquivo, oferece o `client_secret*.json` mais recente em Downloads (pasta conhecida Downloads do Windows, `XDG_DOWNLOAD_DIR` ou `~/Downloads`).
  - O arquivo do cliente permanece em JSON simples (exigido pela biblioteca do Google; um segredo de cliente de App para computador não é confidencial). No Windows, depende da ACL do perfil do usuário; no macOS e no Linux, `auth init` remove permissões de grupo/outros do arquivo, dos diretórios de perfil e de `~/.ytup`. Para um `YTUP_HOME` personalizado, `auth init` restringe as permissões do diretório somente se ele contiver exclusivamente entradas do próprio `ytup` (`client_secret.json`, `config.json`, `profiles`, `tokens`, `state`, `.DS_Store`), emitindo aviso caso contrário para que diretórios compartilhados nunca recebam `chmod` inesperadamente.
  - Substituir um cliente instalado por um client ID diferente exige confirmação ou `--force` e exclui apenas os logins locais vinculados àquele cliente (mantendo tokens de perfis com clientes próprios independentes). Atualizar o segredo do mesmo client ID preserva os logins existentes.
  - `ytup auth status` avisa quando grupo ou outros usuários podem ler o arquivo de segredo do cliente resolvido ou seus diretórios instalados.
- **Pasta realocável**: a entropia DPAPI deriva de `AppName` e os nomes de arquivos não embutem o caminho da pasta, portanto mover `~/.ytup` via `YTUP_HOME` mantém logins e progresso salvo legíveis na mesma máquina e conta de usuário.

## Nenhum segredo na saída

- Tokens, códigos de autorização e segredos do cliente nunca são exibidos, registrados em log nem serializados na saída `--json`, mesmo com `--verbose`.
- O logger da biblioteca cliente do Google permanece em seu `NullLogger` padrão (evitando logs de depuração de códigos de autorização e despejos em nível de erro de URIs de sessão de envio retomável). Corpos de requisição/resposta HTTP nunca são despejados.
- Erros de parsing em `client_secret.json` ou no armazenamento de tokens retornam mensagens genéricas sem ecoar detalhes do parser que possam conter valores secretos.
- Toda saída de erro — tanto texto no terminal quanto envelopes de erro `--json` — passa por `SecretRedactor`, que mascara valores com formato de access tokens, refresh tokens, códigos de autorização ou segredos de cliente como defesa em profundidade.

## Arquivos de entrada

Todo arquivo de entrada fornecido pelo usuário (vídeo, miniatura, legenda, arquivo de descrição, JSON de metadados) é aberto por meio de `InputFileGuard`:

- **Lista de permissões de extensões**: verificada contra listas de permissões por tipo tanto no caminho fornecido pelo usuário quanto no caminho final resolvido (nunca uma lista de bloqueio).
- **Verificação de identidade do handle aberto**: após abrir o arquivo, `InputFileGuard` identifica o **arquivo efetivamente aberto** — no Windows via `GetFinalPathNameByHandleW` somado ao número de série do volume e ID de arquivo de 128 bits (`GetFileInformationByHandleEx` com `FileIdInfo`, com suporte a ReFS e Dev Drive); no Linux via `/proc/self/fd`; no macOS e em outros sistemas Unix resolvendo links simbólicos.
- **Exclusão da pasta de configurações**: recusa qualquer arquivo que se resolva para o `client_secret.json` ativo ou para qualquer arquivo dentro de `~/.ytup` (`config.json`, `profiles/`, `tokens/`, `state/`). Verificar o handle aberto bloqueia pontos/espaços finais, nomes curtos 8.3 do Windows (`YOUTUB~1.JSO`), links simbólicos, junções de diretório e (no Windows) hard links.
- **Mitigação de TOCTOU e verificação de magic bytes**: envios leem a partir do mesmo handle aberto (compartilhamento apenas para leitura), miniaturas devem apresentar assinatura JPEG ou PNG válida e a etapa de envio é abortada se o tamanho ou o horário da última gravação do vídeo tiver mudado após a validação.
