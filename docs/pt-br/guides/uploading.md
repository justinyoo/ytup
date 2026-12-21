# Enviar vídeos

Envie, configure e publique ou agende vídeos no YouTube interativamente, com opções de linha de comando ou a partir de um arquivo de metadados JSON — com retomada automática etapa por etapa em caso de falha.

Todo envio é validado primeiro contra os limites do YouTube, enviado como **privado**, atualizado com miniatura, legendas e playlist e somente então alterado para `unlisted`, `public` ou uma publicação agendada. Se qualquer etapa falhar ou for interrompida, o vídeo permanece privado.

## Modo interativo

Execute `ytup upload` sem flags de metadados para percorrer todos os campos:

```bash
ytup upload
```

- Se você passar apenas o vídeo (`ytup upload --video demo.mp4`), o `ytup` pula a pergunta do arquivo e solicita o restante: título, descrição, tags, miniatura, legendas, títulos e descrições localizados opcionais e privacidade ou agendamento.
- A descrição é aberta em `$VISUAL` ou `$EDITOR`, recorrendo ao Bloco de Notas no Windows e ao `nano` ou `vi` nos demais sistemas. Se o editor retornar imediatamente (como o VS Code sem `--wait` ou o Bloco de Notas com abas), o `ytup` aguarda até você pressionar Enter.
- Se você optar por incluir localizações, o `ytup` solicita o `language` padrão (a menos que os padrões do perfil já o definam) e, em seguida, pede o código, o título e a descrição obrigatória de cada idioma (escrita no editor ou lida de um arquivo `.txt` ou `.md`).
- Quando o perfil possui [padrões de envio](profiles-and-defaults.md#padrões-de-envio-do-perfil), recusar o editor mantém a descrição padrão, abrir o editor a pré-preenche como um modelo editável, deixar as tags em branco mantém as tags padrão e a privacidade padrão aparece primeiro no seletor de visibilidade.
- Antes de enviar, o `ytup` exibe um resumo com o perfil de destino, conta, canal, etapas, escopos necessários e cota e solicita confirmação.

## Opções de linha de comando

Passe os metadados diretamente na linha de comando para envios pontuais ou scripts de shell:

```bash
ytup upload --video demo.mp4 \
  --title "Building AI apps with .NET" \
  --description-file description.md \
  --tags dotnet ai \
  --language en \
  --localized-title "ko=.NET으로 AI 앱 만들기" \
  --localized-description-file ko=description-ko.md \
  --thumbnail thumb.png \
  --caption en=en.srt ko=ko.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2028-01-15T09:00:00+09:00
```

- Ao ler no GitHub, substitua as continuações `\` no final da linha por crases (`` ` ``) no PowerShell ou coloque o comando em uma única linha (no site da documentação, alterne para a aba **PowerShell**).
- `-v` é a forma curta de `--video`, `-m` de `--meta`, `-t` de `--title`, `-d` de `--description` e `-y` de `--yes`.
- `--tags`, `--caption`, `--localized-title`, `--localized-description` e `--localized-description-file` aceitam vários valores separados por espaço ou flags repetidas. As tags também podem ser separadas por vírgula; coloque entre aspas qualquer valor que contenha espaço.
- `--publish-at` deve estar no futuro (horário local se nenhum deslocamento UTC for informado). O YouTube agenda apenas publicações públicas.
- Quando você passa qualquer flag de metadados além de `--video`, o `ytup` solicita apenas os valores obrigatórios que ainda estiverem faltando: o arquivo de vídeo, o título e `language` quando `localizations` estiver definido (a menos que os padrões do perfil forneçam o idioma).

Consulte [Comandos e opções](../reference/commands.md#comando-upload) para ver todas as opções de `upload`.

## Metadados JSON

Armazene metadados de envio reutilizáveis em um arquivo JSON com validação e preenchimento automático por esquema no VS Code:

```bash
# Opcional: valide localmente sem consumir cota
ytup validate video.json
ytup upload --video demo.mp4 --meta video.json --dry-run
ytup upload --video demo.mp4 --meta video.json
```

As opções da CLI sobrescrevem os metadados JSON campo a campo, e ambos sobrescrevem os padrões de envio do perfil. Consulte [Metadados JSON e esquema](../reference/metadata-schema.md) para ver o exemplo completo do esquema, a precedência de mesclagem e as regras de resolução de caminhos.

Experimente o exemplo pronto do repositório (incluindo um vídeo de teste de 10 segundos, descrições multilíngues, miniatura e legendas) em [`samples/`](../../../samples/):

```bash
ytup upload --meta samples/video.json --dry-run
```

## Retomada e `--restart`

Pressionar Ctrl+C interrompe o `ytup` de forma limpa em qualquer prompt ou etapa com código de saída `130`. Se um comando não parar imediatamente, pressione Ctrl+C novamente (após meio segundo) para encerrar na hora.

O `ytup` salva o progresso de envio após cada etapa concluída, isolado por perfil:

- **Retomar após falha ou Ctrl+C**: corrija a causa (por exemplo, verifique seu canal para usar miniaturas personalizadas ou restabeleça a conexão de rede) e execute exatamente o mesmo comando novamente. As etapas concluídas são ignoradas e um envio de arquivo interrompido retoma a partir da sessão de envio retomável salva.
- **Proteção contra duplicatas**: se todas as etapas já estiverem concluídas para aquele arquivo e perfil, o `ytup` informa a URL do vídeo existente e encerra com código `0` em vez de enviar uma duplicata.
- **Metadados alterados em um arquivo já enviado**: se você editar `title`, `description`, `tags`, `category`, `language`, `localizations` ou flags de status e executar `ytup upload` novamente, o `ytup` avisa que essas alterações não foram aplicadas e exibe um comando `ytup update` para aplicá-las.
- **Iniciar um novo envio com `--restart`**: ignora o progresso salvo e envia o arquivo como um vídeo totalmente novo (o vídeo anterior permanece no YouTube). O progresso salvo é descartado somente imediatamente antes de o envio real começar, portanto `--restart --dry-run` ou recusar a confirmação mantém o progresso salvo intacto.

Consulte [Limites e cota da YouTube API](../reference/limits-and-quota.md) para regras de validação e detalhes de cota, e [Visão geral da arquitetura](../architecture/overview.md#fluxo-de-envio) para entender como o pipeline de envio retomável funciona internamente.
