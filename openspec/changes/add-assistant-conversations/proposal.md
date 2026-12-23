## Why

Hoje o chat com o Claude é uma tela escondida: "Criar com Claude" fica em Automações e "Editar com Claude" só aparece dentro do editor de cada automação. A conversa vive só na memória da tela, então fechar a aba ou navegar apaga tudo, e nada impede de reabrir o chat e aplicar de novo a mesma proposta (criando uma cópia ou refazendo a edição por cima). O assistente precisa virar um lugar fixo do produto, com histórico, que sabe de qual automação se fala e que nunca repete uma ação já feita.

## What Changes

- **Nova tela "Assistente"** na sidebar (`/assistant` e `/assistant/:conversationId`), com a lista de conversas ao lado do chat. Os atalhos "Criar com Claude" e "Editar com Claude" passam a abrir essa tela (as rotas antigas redirecionam).
- **Conversas gravadas no servidor** (SQLite local): mensagens, respostas tipadas (perguntas, pedidos de caminho, propostas), caminhos validados e estado de cada proposta. Reabrir, listar, renomear e excluir conversas. **BREAKING**: a conversa deixa de ser "sem estado no servidor" (RN-I01): o cliente envia só a nova mensagem e o servidor monta o histórico.
- **Alvo deduzido, sem seletor**: a pessoa só descreve o que quer. O Claude recebe a lista das automações existentes (id não; só nome e descrição) e decide pela conversa se é uma **criação** ou a **edição** de uma delas; se houver dúvida (nome parecido, mais de uma candidata), ele pergunta. Ao identificar a automação, o Noctua a carrega e o Claude refaz a proposta em cima do arquivo atual. O alvo fica gravado na conversa e fixo depois de definido; o atalho "Editar com Claude" do editor já começa a conversa com a automação como alvo. Depois de criar uma automação, a conversa passa a ter essa automação como alvo.
- **Ação aplicada uma única vez**: cada proposta tem estado (pendente, aplicada, descartada, substituída). Confirmar é atômico e idempotente: reabrir a conversa, atualizar a tela, clicar duas vezes ou repetir a requisição nunca cria nem edita de novo. A proposta aplicada aparece como "Aplicada" com link para a automação; para mudar algo, o usuário pede uma nova proposta na conversa.
- Alvo que deixou de existir (automação excluída) bloqueia novas aplicações e avisa; a conversa continua legível.
- Regras novas **RN-I14 a RN-I21** em `docs/02 - Regras de negócio/Assistente de automações.md` e um ADR.

## Capabilities

### New Capabilities
- `assistant-conversations`: conversa persistida, alvo, estado da proposta e aplicação única.

### Modified Capabilities
- `automation-assistant`: a conversa deixa de ser sem estado; envio e confirmação passam a referenciar a conversa (requisitos `MODIFIED`).
- `frontend-automation-assistant`: tela própria com lista de conversas, alvo e propostas aplicadas (requisitos `MODIFIED`).
- `frontend-shell`: item "Assistente" na sidebar (requisito `ADDED`).

## Impact

- Backend: módulo `AutomationAssistant` (agregado `AssistantConversation`, comandos/queries de conversa, `SendAssistantMessage` e `CreateFromAssistant` recebem `ConversationId`), nova migração EF, controller `/api/v1/assistant/conversations`, evento em tempo real opcional.
- Frontend: `pages/assistant` (lista + chat), `useAssistantChat` troca estado em memória por serviço, `Sidebar`, `router.tsx`, atalhos em `AutomationsPage` e `AutomationEditorPage`.
- Dados: conversas guardam texto que o usuário digitou e caminhos informados; ficam só em `~/.noctua/noctua.db`, nunca segredos (a guarda da proposta continua recusando valores de segredo).
- Docs: `Assistente de automações.md`, `Glossário.md`, ADR e `ordem-de-execucao.md`.
