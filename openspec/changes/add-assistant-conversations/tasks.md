## 1. Regras e decisões

- [x] 1.1 Acrescentar RN-I14 a RN-I21 em `docs/02 - Regras de negócio/Assistente de automações.md` (conversa gravada, alvo, estado da proposta, aplicação única, limites/privacidade, exclusão) e verificar que cada ID citado em `specs/` existe
- [x] 1.2 Atualizar `Glossário.md` (conversa do assistente, alvo, proposta aplicada), registrar o ADR "Conversas do assistente gravadas e aplicação única" e a linha no `Registro de decisões`; verificar links
- [x] 1.3 Registrar a mudança em `openspec/ordem-de-execucao.md` (fora da sequência) e verificar a tabela

## 2. Domínio

- [x] 2.1 Agregado `AssistantConversation` com `AssistantMessage` (título, alvo, caminhos, limites RN-I01) e verificar criação válida/inválida e limite por testes
- [x] 2.2 Estado da proposta (`Pending/Applied/Discarded/Superseded`) com transições no agregado; verificar por tabela, incluindo que `Applied` nunca volta a `Pending` e que nova proposta substitui a pendente
- [x] 2.3 Regra "alvo fixo": definido na criação, preenchido na criação confirmada, imutável com mensagens; verificar os três casos

## 3. Infraestrutura

- [x] 3.1 Mapeamento EF, repositório via `IUnitOfWork` e migração (`AssistantConversations`, `AssistantMessages`); verificar migração aplicada em SQLite real de arquivo temporário
- [x] 3.2 Reivindicação `Pending→Applying` com trava de versão do agregado (concorrência otimista), gravada antes de aplicar, e `Applied` ao final; verificar com duas chamadas concorrentes (uma vence, a outra 409)

## 4. Aplicação

- [x] 4.1 Commands/queries de conversa (criar, listar, obter, renomear, excluir) com validators e respostas; verificar por testes de handler
- [x] 4.2 `SendAssistantMessage` por `ConversationId`: monta o histórico gravado, usa o alvo da conversa para o prompt de edição, grava mensagem e resposta num só commit, nada gravado em erro ou cancelamento; verificar com o CLI falso (pergunta, proposta, erro)
- [x] 4.3 Marcar propostas anteriores como `Superseded` e permitir `Discard`; verificar estados após ajuste e descarte
- [x] 4.4 `CreateFromAssistant` por `ConversationId` + `MessageId`: aplica uma única vez, define o alvo após criação, recusa alvo excluído, mantém pendente se falhar; verificar criação, edição, repetição (409), caminho sumido e nome em conflito
- [x] 4.5 Validação de caminho gravando o caminho na conversa (RN-I04, RN-I12); verificar pasta sensível recusada e caminho persistido ao reabrir

## 5. API

- [x] 5.1 Endpoints `/api/v1/assistant/conversations` (lista, obter, criar, renomear, excluir, mensagens, validar caminho, aplicar, descartar) e remoção de `/assistant/messages` e `/assistant/create`; verificar com testes de integração (SQLite real, CLI falso)
- [x] 5.2 Teste de ponta a ponta: conversar, reabrir, aplicar, reabrir e tentar aplicar de novo (409, uma só automação); verificar que passa

## 6. Frontend

- [x] 6.1 `assistantService` com os novos endpoints e tipos; verificar testes do serviço
- [x] 6.2 `useAssistantConversations` (lista, criar, renomear, excluir) e `useAssistantChat` sobre o servidor (sem estado local como fonte); verificar testes dos hooks, incluindo recarregar
- [x] 6.3 Página do Assistente: painel de conversas, seletor de alvo, cabeçalho "Editando: …", cartão de proposta com estado (pendente/aplicada/descartada/substituída), tratamento de 409 e alvo excluído; verificar testes de componente
- [x] 6.4 Item "Assistente" na sidebar, rotas `/assistant` e `/assistant/:conversationId`, redirecionamento das rotas antigas e atalhos em `AutomationsPage` e `AutomationEditorPage`; verificar testes de navegação
- [x] 6.5 Atualizar `docs/07 - Estrutura de Pastas/Frontend.md` e `Backend.md` e conferir `npm run build`/`lint`/testes e `dotnet test` passando

## 7. Alvo deduzido pelo Claude (sem seletor)

- [x] 7.1 RN-I15 reescrita (alvo deduzido; atalho do editor) em `docs/02 - Regras de negócio/Assistente de automações.md` e nota no ADR-15; verificar links e que o texto dos specs bate
- [x] 7.2 Domínio: `AssignInferredTarget` (só com alvo vazio; substitui propostas pendentes anteriores); verificar por testes (atribui, não troca alvo existente, substitui pendentes)
- [x] 7.3 Prompt e parser: campo `target` (nome) em `question`/`proposal`, regras de criar x editar x perguntar e bloco `<automacoes_existentes>` (nome e descrição, tratados como dados); verificar que o parser lê o campo e que o prompt do modo sem alvo o descreve
- [x] 7.4 Turno do assistente: resolver o nome contra o catálogo (inexistente volta como correção), refazer a proposta em modo de edição sem gastar correção, devolver o alvo na resposta; verificar com o CLI falso (edição deduzida, criação, pergunta com alvo, nome inexistente)
- [x] 7.5 Conversa: gravar o alvo deduzido e devolvê-lo no envio (id e nome); verificar que a conversa reaberta mostra o alvo e que aplicar edita a automação
- [x] 7.6 Frontend: remover o `TargetPicker`, atualizar o alvo da conversa a partir da resposta do envio e manter `?automation=`; verificar testes de hook e de página

