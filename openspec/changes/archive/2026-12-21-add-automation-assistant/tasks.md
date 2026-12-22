## 1. Contratos e prompt

- [x] 1.1 Contratos de Application: `AssistantMessage`, `AssistantReply` (`question` e `proposal`), `PathRequest`, `PathFacts`, requests e responses da API; verificar com testes de serialização
- [x] 1.2 `AssistantPrompt` em código (formato de importação, tipos de ação, permissões, variáveis, lições, privilégio mínimo, regra de perguntar caminhos) e montagem do prompt a partir dos enums; verificar com teste que o prompt cita todos os valores dos enums usados
- [x] 1.3 Parser da resposta do Claude (JSON com cerca de código e texto ao redor, esquema estrito); verificar com fixtures válidas, malformadas e com texto extra

## 2. Caminhos

- [x] 2.1 `AssistantPathService` sobre o `WorkspacePathInspector`: existe, pasta ou repositório, links simbólicos, pastas sensíveis, branch padrão, arquivos de projeto; verificar com pastas e repositórios git temporários
- [x] 2.2 Endpoint `POST /api/v1/automation-assistant/paths/validate`; verificar pasta sensível, inexistente e repositório válido
- [x] 2.3 Saneamento dos fatos antes de entrar no prompt; verificar com nomes de arquivo maliciosos

## 3. Conversa

- [x] 3.1 `AssistantConversationService`: monta a instrução, chama `IClaudeCodeRunner` sem ferramentas e em pasta temporária vazia, aplica timeout e limites; verificar com o CLI falso que as ferramentas vão negadas e a pasta está vazia
- [x] 3.2 `ProposalGuard` (sem `unrestricted`, `pushCode` só com intenção de PR, sem segredos, sem caminhos fora dos informados); verificar cada recusa com testes
- [x] 3.3 Laço de correção (formato inválido e proposta recusada, até 2 rodadas) e análise da proposta com `AnalyzeImportCommand`; verificar com respostas sequenciais do CLI falso
- [x] 3.4 `POST /api/v1/automation-assistant/messages` com 400 (histórico grande), 409 (Claude indisponível) e 502 (resposta inválida); verificar cada status em teste de integração com SQLite real

## 4. Criação

- [x] 4.1 `CreateFromAssistantCommand`: reanálise com `analysisHash`, cadastro ou reaproveitamento de espaços de trabalho, importação como cópia em conflito de nome, resolução de pendências, rascunho; verificar com teste de integração
- [x] 4.2 Desfazer o que o pedido criou quando uma etapa falha; verificar com falha forçada no meio
- [x] 4.3 `POST /api/v1/automation-assistant/create`; verificar caminho que sumiu e nome em conflito

## 5. Frontend

- [x] 5.1 `assistantService`, tipos e hooks (`useAssistantChat`, `useValidatePath`, `useCreateFromAssistant`); verificar com testes com service falso
- [x] 5.2 Extrair `ImportSummaryView` de `ImportModal` e reaproveitar; verificar que a importação continua igual
- [x] 5.3 `AssistantPage` em `/automations/assistant`: mensagens, campo com Enter/Shift+Enter, indicador de resposta, cancelar, exemplos, aviso de consumo
- [x] 5.4 `PathRequestCard` com validação e erros; verificar caminho válido e recusado
- [x] 5.5 Revisão da proposta com "Pedir ajustes" e "Criar rascunho" levando ao editor; nome em conflito
- [x] 5.6 Botão "Criar com Claude" em Automações, desabilitado com motivo quando o Claude não está pronto; limite de turnos com "Nova conversa"

## 6. Documentação e fechamento

- [x] 6.1 Regra de negócio `Assistente de automações` (RN-I01 a RN-I09) e ADR da conversa sem estado e sem ferramentas; atualizar o índice dos docs
- [x] 6.2 `dotnet build`, `dotnet test`, `npm run lint`, `test` e `build` verdes
- [x] 6.3 Teste manual com o Claude real: pedir "buscar MacBook abaixo de R$ 5.000 a cada hora e salvar em Downloads" e "corrigir bugs no meu repositório", conferindo as perguntas de caminho, a revisão e o rascunho criado
