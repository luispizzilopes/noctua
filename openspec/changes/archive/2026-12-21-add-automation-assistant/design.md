## Context

O backend já sabe validar, analisar e criar automações a partir do formato de importação (`add-automation-import-export`), cadastrar espaços de trabalho com a política de pastas sensíveis (`add-workspaces-and-secrets`) e falar com o Claude apenas por `IClaudeCodeRunner` (`add-claude-code-runner`). O frontend (`add-frontend`) já tem a lista de automações, o resumo de revisão da importação e o editor. O assistente liga essas peças: o Claude produz um arquivo de importação por conversa, o Noctua valida e o usuário revisa antes de criar.

## Goals / Non-Goals

**Goals:** pedir a automação em linguagem natural; o Claude pergunta o que falta, em especial caminhos; revisão antes de criar; criação sempre como rascunho; privilégio mínimo; nada lido do disco além de fatos sobre caminhos que o usuário informou.

**Non-Goals:** ativar ou executar a automação; editar uma automação existente por conversa; o Claude ler o conteúdo de repositórios para escrever instruções melhores (fica para depois); salvar conversas; gerar quadros ou perfis além dos citados no arquivo; canais externos.

## Decisions

- **Conversa sem estado.** O cliente reenvia o histórico a cada turno (limites: 24 mensagens, 20 mil caracteres, 3 min por resposta). O servidor não guarda nada, o que simplifica cancelamento, reinício e testes. A alternativa de retomar sessão do Claude (`ResumeSessionId`) foi descartada: amarra a conversa ao disco do `claude` e dificulta o limite de turnos.
- **Chamada ao Claude sem ferramentas.** `ClaudeInvocation` com pasta de trabalho temporária vazia, `AllowedTools = []`, todas as ferramentas conhecidas em `DisallowedTools`, sem MCP, `MaxTurns = 1`, modelo do perfil padrão e `AppendSystemPrompt` com o prompt do assistente. Nunca `--dangerously-skip-permissions`. O histórico entra como texto na instrução, com as mensagens do usuário delimitadas para não se confundirem com as regras.
- **Prompt do assistente** gerado em código (`AssistantPrompt.Build()`, com os valores dos enums vindos dos próprios enums) com: o formato de importação e seus enums, os tipos de ação e o que cada permissão libera, as variáveis (`{nome}`, `{etapas.chave.campo}`, `{execucao.data}`, `{execucao.hora}`, `{item}`), as lições já aprendidas (etapa de Código exige repositório e o Noctua é quem envia a branch e abre o PR; etapas com comandos usam um comando simples por vez, sem pipes; escrever arquivo exige `writeFiles`; etapa sem shell não sabe a hora), o privilégio mínimo e a obrigação de perguntar caminhos.
- **Protocolo de resposta em JSON.** `{ "kind": "question", "message", "suggestions"?, "needs"?: [{ "key", "label", "expects": "Folder|Repository" }] }` ou `{ "kind": "proposal", "message", "intent": { "opensPullRequests": bool }, "file": <formato de importação> }`. O servidor extrai o JSON (tolera cerca de código e texto ao redor), valida o esquema e, se falhar, faz uma correção automática antes de responder 502.
- **Caminhos informados pelo cliente e revalidados a cada turno.** O cliente manda `paths: [{ key, path }]`; o servidor valida de novo (`AssistantPathService`, sobre o `WorkspacePathInspector` do cadastro de espaços: caminho absoluto, pastas sensíveis antes e depois de resolver links, existência, pasta ou repositório git, branch padrão, e nomes de arquivos de projeto da raiz como `package.json` e `*.sln`) e injeta no prompt só os fatos, com nomes saneados. O conteúdo da pasta nunca é lido, e nenhum caminho do cliente é confiado sem validação.
- **Proposta = arquivo de importação.** Reaproveita `AnalyzeImportCommand` (mesmas regras, mesmo resumo, mesmo `analysisHash`). Pendências de espaço de trabalho são ligadas às chaves cujos caminhos foram informados.
- **Guarda da proposta (`ProposalGuard`).** Recusa: `unrestricted`; `pushCode` sem `intent.opensPullRequests`; padrões de segredo conhecidos (chaves, tokens) nas instruções; caminhos absolutos fora dos informados; mais de N etapas. Cada recusa volta ao Claude como erro para corrigir (até 2 rodadas); persistindo, o usuário vê a mensagem.
- **Criação em uma chamada** `POST .../create` com o arquivo, o `analysisHash`, os caminhos e, se preciso, um novo nome. O servidor reanalisa (o hash precisa bater, então ninguém troca o arquivo entre revisão e confirmação), cadastra ou reaproveita os espaços de trabalho (`CreateWorkspaceCommand`, nome = chave, branch base dos fatos), importa com a decisão "copiar" em conflito de nome (nunca substitui) e resolve as pendências com `ResolvePendency`. Termina em rascunho. Falhas no meio desfazem o que o próprio pedido criou.
- **Cancelamento** pelo `CancellationToken` da requisição HTTP; o runner já encerra a árvore de processos.
- **Frontend.** Página `/automations/assistant` com `useAssistantChat` (mensagens, caminhos, estado de envio, `AbortController`). O resumo de revisão hoje dentro de `ImportModal` é extraído para um componente `ImportSummaryView` compartilhado. Estado da conversa só em memória da tela.
- **Segurança de dados.** Entradas do usuário e nomes vindos do disco entram no prompt como dados delimitados; a saída do Claude nunca é executada, só validada e mostrada. Segredos viram pendência, nunca texto.

## Risks / Trade-offs

- [O Claude erra o formato ou inventa campos] → validação estrita, correção automática, resumo para revisão humana.
- [Instruções fracas por não ler o repositório] → o usuário revisa e edita no editor; leitura do repositório é um passo futuro.
- [Consumo de uso do Claude] → limites de turnos e tamanho, aviso na tela, cancelamento.
- [Prompt envelhece com o formato] → o prompt é gerado a partir dos enums do código onde possível e coberto por testes com o CLI falso.
- [Injeção por nomes de arquivos] → saneamento e delimitação dos fatos; a proposta passa pela guarda de qualquer jeito.

## Migration Plan

Sem migração de dados (conversa não é persistida). Nova rota e nova página; reversão removendo o botão e o controller.

## Open Questions

- Limite de turnos e de tamanho do histórico: 24 mensagens e 20 mil caracteres são ponto de partida e podem mudar com o uso.
- Se o assistente deve, no futuro, editar uma automação existente por conversa ou ler o repositório para propor instruções melhores.
