## 1. Domínio

- [x] 1.1 Value object `ApprovalPolicy` (`OnExpire`, `MaxExtensions`) com `ValidateFor(destino)`; verificar com testes para destino somente leitura, com escrita, com comandos e com PR
- [x] 1.2 `Approval.Extend`, decisão `AutoApproved` e idempotência da transição; verificar com `FakeClock`, limite de prorrogações e aprovação já decidida

## 2. Aplicação

- [x] 2.1 Validar a política no salvamento e na ativação da automação; verificar erro ao combinar "seguir" com destino de efeito
- [x] 2.2 Ramificar `ExpireApprovalsCommand` entre expirar e seguir automaticamente; verificar que "seguir" reenfileira a próxima etapa e que a execução repetida do job não duplica
- [x] 2.3 `ExtendApprovalCommand` e reagendamento do aviso de 1 h; verificar que o aviso é reenviado para o novo prazo
- [x] 2.4 `GetApprovalReviewQuery` com permissões efetivas, comandos, sites e espaço de trabalho; verificar com etapa de código e etapa de pesquisa

## 3. Persistência e API

- [x] 3.1 Migration `AddApprovalPolicy`; verificar em SQLite real, com versões antigas assumindo `Expire`
- [x] 3.2 Rotas `POST /runs/{id}/approval/extend` e `GET /runs/{id}/approval/review` (resumo de efeitos); verificar no Swagger e erros 409 no limite e em aprovação decidida

## 4. Frontend

- [x] 4.1 Campo "Ao expirar" na ligação do editor de fluxo, com aviso quando o destino tem efeito; verificar erro por campo vindo da API
- [x] 4.2 Painel de aprovação com resumo de efeitos e botões de prorrogar; verificar com `extractApiError` no limite de prorrogações
- [x] 4.3 Marca "aprovada automaticamente" no histórico da execução; verificar na tela de detalhe

## 5. Documentação e ponta a ponta

- [x] 5.1 Ajustar RN-S09 e registrar RN-S26 a RN-S29 em `Etapas e cascata.md`, e a decisão no `Registro de decisões`
- [x] 5.2 Teste ponta a ponta com CLI falso: pesquisa → aprovação que segue sozinha; e etapa de código que expira; verificar estados finais
