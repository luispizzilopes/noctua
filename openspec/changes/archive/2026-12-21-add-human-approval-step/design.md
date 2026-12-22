## Context

`add-cascade-flow` entrega `Approval`, `ApprovalExpirationJob` e `ExpireApprovalsCommand` (expiração simples e aviso 1 h antes). `add-step-execution` calcula as permissões efetivas de uma etapa. Esta mudança só ajusta o ciclo de vida da aprovação; não cria outro mecanismo de pausa.

## Goals / Non-Goals

**Goals:** política de expiração explícita e segura, prorrogação, revisão informada.

**Non-Goals:** aprovação por canais externos (fora de escopo), múltiplos aprovadores (instância é de uma pessoa), mudar as regras de rejeição (RN-S22 a RN-S25).

## Decisions

- **`ApprovalPolicy` (value object)** na ligação: `OnExpire { Expire | Continue }` e `MaxExtensions` (padrão 3, de 0 a 10). Fica na definição da versão da automação (coluna JSON em `StepLinks`, `LinkDocument.ApprovalPolicy` no documento), então alterar a política gera nova versão (RN-A08) e não afeta execuções em andamento (RN-A09).
- **Regra de segurança no domínio**: `ApprovalPolicy.ValidateFor(StepDefinition target)` retorna `ErrorOr`, recusando `Continue` se o destino tiver qualquer permissão de efeito. A mesma checagem roda no salvamento (`CommandValidator` da automação) e na ativação, porque a permissão do destino pode mudar depois.
- **`Approval`** copia a política na hora do pedido (`OnExpire`, `MaxExtensions`) e ganha `ExtensionCount`, `Extend` e a decisão `AutoApproved`. A cópia evita recarregar a definição no job de expiração e respeita RN-A09. `Extend` zera `WarnedAt` para o aviso ser reenviado; prorrogar um prazo já vencido conta a partir de agora.
- **`ExpireApprovalsCommand`** passa a ramificar: `Expire` mantém o comportamento atual; `Continue` resolve a aprovação como `AutoApproved` e reenfileira a próxima etapa pelo mesmo caminho de uma aprovação manual, evitando lógica duplicada.
- **Resumo de efeitos** montado em uma query (`GetApprovalReviewQuery`, rota própria `GET /runs/{id}/approval/review`) com as permissões efetivas da etapa de destino (`step.Permissions` ou o padrão do tipo de ação); não é persistido, para refletir sempre a definição da versão em uso. A rota é separada do `GET` da execução porque `RunResponse` é montado em muitos lugares (tempo real, listas) e carregar a definição em todos seria caro.
- **Reentrância**: o job pode rodar duas vezes sobre a mesma aprovação; a transição `Pending → AutoApproved` é idempotente no agregado.

## Risks / Trade-offs

- [Seguir automaticamente reduz a segurança que a aprovação dá] → só em etapas sem efeito (RN-S27), padrão continua "expirar" e o histórico marca a decisão.
- [Permissão do destino muda depois de salvar a política] → revalidação na ativação e na criação de nova versão.

## Migration Plan

Migration `AddApprovalPolicy` acrescenta `ApprovalPolicy` (JSON) em `StepLinks` e `OnExpire`, `MaxExtensions` e `ExtensionCount` em `Approvals`. Linhas existentes assumem `Expire`, 3 prorrogações e 0 usadas, definidos como valores padrão das colunas (a decisão `AutoApproved` é só um valor novo do texto da coluna `Decision`).
