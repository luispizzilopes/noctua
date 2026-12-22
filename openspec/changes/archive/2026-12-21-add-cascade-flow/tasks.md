## 1. Domínio

- [x] 1.1 Entidades `Approval`, `ItemRun`, `StepOutputVersion`, `ConditionEvaluation` no `Run` e métodos `RequestApproval`, `Approve`, `RejectEnd`, `RejectRedo`, `Expire`; verificar com testes de transição e limite de refações
- [x] 1.2 `NextStepResolver` (ordem das saídas, caso contrário, sem ação, atraso, horário de início, aprovação, blocos de repetição, opcional); verificar com testes cobrindo o exemplo "Novas features do Kerdos"
- [x] 1.3 Cálculo do estado final; verificar com testes para cada um dos quatro estados de conclusão

## 2. Condições

- [x] 2.1 `StatusConditionEvaluator` e `FieldConditionEvaluator` com todos os operadores; verificar com testes de tipos (número, texto, lista, booleano)
- [x] 2.2 `NaturalLanguageConditionEvaluator` via `IClaudeCodeRunner` (1 turno, sem ferramentas, perfil padrão) com 2 tentativas para resposta ambígua; verificar com fixtures SIM, NAO e ambígua

## 3. Integração com o motor

- [x] 3.1 Substituir `LinearNextStepResolver` e persistir avaliações antes da decisão; verificar que reinício não reavalia
- [x] 3.2 Repetição por item com `{item}`, máximo de itens, "não processados" e lista de resultados após o bloco; verificar com teste de 7 itens e máximo 5
- [x] 3.3 Migration `AddCascadeFlow`; verificar em SQLite real

## 4. Aprovações

- [x] 4.1 `ApproveStepCommand` (com edição de saída) e `RejectStepCommand` (encerrar ou refazer com comentário obrigatório); verificar 400 sem comentário e 409 no limite
- [x] 4.2 `ApprovalExpirationJob` + `ExpireApprovalsCommand` com aviso 1 h antes; verificar com `FakeClock`
- [x] 4.3 Rotas `POST /runs/{id}/approval/approve` e `/reject` em `RunController`; verificar no Swagger

## 5. Ponta a ponta

- [x] 5.1 Teste de integração do exemplo "Novas features do Kerdos" (Pesquisa → condição → Plano → aprovação → repetição por feature com PR) com CLI falso; verificar estados, PRs por item e estado final
