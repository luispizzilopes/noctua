## Context

O `SendAssistantMessageUseCase` recebe o histórico inteiro a cada mensagem e o `CreateFromAssistantUseCase` recebe a proposta (`FileContent` + `AnalysisHash`) e o `AutomationId` opcional; o frontend guarda tudo em `useAssistantChat` (memória). A edição já existe (RN-I10/I11), mas só pelo editor da automação. Ver proposal.md.

## Goals / Non-Goals

**Goals:**
- Conversa persistida e retomável; alvo explícito e visível; aplicação de proposta exatamente uma vez, mesmo com cliques duplos, requisições repetidas ou duas abas.
- Manter todas as proteções atuais (RN-I01 a RN-I13): sem ferramentas, guarda da proposta, caminhos revalidados, rascunho.

**Non-Goals:**
- Desfazer uma aplicação, retenção/limpeza automática de conversas, busca no histórico, compartilhar conversa, streaming token a token.
- Migrar conversas antigas (elas só existiam em memória).

## Decisions

1. **Agregado `AssistantConversation`** (raiz) com `AssistantMessage` filhas. Campos da conversa: `Id`, `Title`, `TargetAutomationId?`, `Paths` (chave→caminho, JSON), `CreatedAt`, `UpdatedAt`. Mensagem: `Sequence`, `Role`, `Content`, `ReplyJson?` (tipo, sugestões, pedidos de caminho, proposta com `FileContent` e hash), `ProposalState` (`None|Pending|Applied|Discarded|Superseded`), `AppliedAt?`, `AppliedAutomationId?`. Regras no agregado (limites RN-I01, transições de estado). *Alternativa*: guardar a conversa como um blob JSON único; rejeitada porque o estado da proposta precisa de atualização atômica e consulta.
2. **Servidor monta o histórico**: `SendAssistantMessageRequest` passa a `{ ConversationId, Content, Paths? }`. Sem `ConversationId` a conversa é criada na primeira mensagem (com `AutomationId` opcional, o alvo). O limite de mensagens/tamanho continua, agora medido no que está gravado. A mensagem do usuário só é gravada junto com a resposta (um `CommitAsync`); resposta cancelada ou com erro não deixa mensagem pendurada.
3. **Alvo deduzido e fixo por conversa**: `TargetAutomationId` começa vazio (ou preenchido pelo atalho do editor) e só é definido uma vez, por três vias: o atalho do editor ao criar a conversa; o Claude identificando a automação pela conversa (decisão 10); ou a criação confirmada (a conversa de criação vira edição da automação criada). O prompt de edição (`AssistantEditService`) lê o alvo da conversa, não do cliente. Definido o alvo, ele não muda; para outra automação, nova conversa.
4. **Aplicação única por reivindicação com trava de versão**: o endpoint de aplicar recebe só `ConversationId` + `MessageId`; o conteúdo da proposta (arquivo, hash, flag de PR) vem da mensagem gravada, nunca do cliente. O use case carrega a conversa, chama `BeginApply` (`Pending → Applying`, ou `Applying` abandonado há mais de 2 min) e grava com `CommitAsync`; a versão do agregado (`AggregateRoot.Version`, token de concorrência) faz a segunda confirmação simultânea falhar (o `RetryOnConcurrencyBehavior` repete o command, que então vê `Applying`/`Applied` e responde 409). Só depois chama o `CreateFromAssistantUseCase` existente (criação/edição). Sucesso: `CompleteApply` (`Applied`, `AppliedAt`, `AppliedAutomationId`, alvo preenchido se era criação). Falha ou exceção: `AbortApply` devolve a proposta a `Pending`. A criação atual faz vários commits, por isso a reivindicação é persistida antes (e não no mesmo commit da automação); o prazo de 2 min cobre o processo que cai no meio. *Alternativa*: confiar só em desabilitar o botão; rejeitada (não protege reabrir, aba dupla nem repetição de requisição).
5. **Só a última proposta pendente é aplicável**: ao chegar uma nova proposta, as anteriores `Pending` viram `Superseded`. Propostas `Applied` ficam como histórico e nunca voltam a `Pending`.
6. **Alvo excluído**: `TargetAutomationId` fica como referência sem FK rígida; a leitura devolve `targetMissing=true`; enviar mensagem e aplicar proposta são recusados com 409 `TargetMissing` (não há o que editar), e o histórico continua legível. Excluir a automação não apaga a conversa.
7. **API**: `GET/POST /api/v1/assistant/conversations`, `GET /{id}` (com mensagens), `PATCH /{id}` (título), `DELETE /{id}`, `POST /{id}/messages`, `POST /{id}/paths/validate` (mantém a validação atual, grava o caminho na conversa), `POST /{id}/messages/{messageId}/apply`. Os endpoints atuais `/assistant/messages` e `/assistant/create` são removidos (frontend e backend vão juntos, mesmo processo).
8. **Frontend**: rotas `/assistant` e `/assistant/:conversationId`; `/automations/assistant` e `/automations/:id/assistant` redirecionam (o segundo cria/abre conversa ligada à automação). Página com painel de conversas + chat; cartão de proposta com estado. `useAssistantChat` vira hook sobre `assistantService` (Page → Hook → Service). Título automático pelas primeiras palavras da primeira mensagem, editável.
9. **Cancelamento**: continua abortando a requisição; como a gravação é no fim, nada fica gravado.

10. **Claude deduz criar ou editar**: sem alvo, cada turno leva um bloco `<automacoes_existentes>` (até 100 mais recentes: nome e descrição curta, tratados como dados, nunca valores de segredo) e o prompt explica a regra: pedido de mudança numa automação existente → resposta com `"target": "<nome exato>"`; pedido novo → sem `target`; dúvida → `question` com os nomes como sugestões. O campo vale em `question` e em `proposal`. O servidor resolve o nome (sem diferenciar maiúsculas) contra o catálogo; nome inexistente volta ao Claude como correção. Ao receber `target` numa **proposta**, o servidor carrega a automação (`AssistantEditService`) e **refaz o turno em modo de edição** (o Claude vê `<automacao_atual>`), sem gastar uma das correções; numa **pergunta**, só grava o alvo. A conversa grava o alvo (`AssignInferredTarget`, só se ainda vazio) e marca como substituídas as propostas pendentes feitas antes dele, porque nasceram como criação. Pelo nome (e não pelo id) para o Claude errar menos e os testes usarem fixtures estáticas. *Alternativa*: seletor na tela; rejeitada a pedido. *Alternativa*: heurística no servidor (casar o nome na mensagem); rejeitada, frágil. Se o Claude errar e propuser uma "criação" com nome já existente, a aplicação oferece cópia com novo nome e nunca substitui (RN-I08).

## Risks / Trade-offs

- [O Claude confunde criar com editar] → ele pergunta na dúvida; a revisão mostra "Editando: X" antes de aplicar; nome repetido nunca sobrescreve; o alvo é conferido de novo na aplicação (`AssistantEditRules`).
- [Nomes e descrições das automações vão ao Claude do próprio usuário] → só nome e descrição curta, como dados; sem segredos, caminhos nem definição completa até o alvo ser identificado.

- [Conversa gravada contém caminhos e texto livre] → fica só no banco local; segredos continuam proibidos pela guarda; usuário pode excluir a conversa.
- [Duas abas aplicam ao mesmo tempo] → transição atômica `Pending→Applying`; a perdedora recebe 409.
- [Processo cai entre a reivindicação e o desfecho] → `Applying` abandonado por mais de 2 min pode ser reivindicado de novo; dentro da janela a segunda tentativa recebe 409.
- [Histórico grande] → limites de RN-I01 mantidos; "Nova conversa" continua sendo a saída.
- [BREAKING na API do assistente] → sem clientes externos; testes de integração atualizados.

## Migration Plan

Migração EF cria as tabelas de conversa e mensagem; sem dados a migrar. Rollback: reverter a migração (conversas gravadas se perdem).
