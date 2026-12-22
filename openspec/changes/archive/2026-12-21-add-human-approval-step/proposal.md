## Why

A aprovação manual já existe (RN-S08, RN-S22 a RN-S25, `add-cascade-flow`), mas é rígida: ao vencer o prazo a execução sempre termina "Expirada" (RN-S09), o usuário não pode ganhar tempo e, ao aprovar, não vê o que a próxima etapa vai poder fazer. Para automações com efeito externo (PR, e-mail, planilha) a aprovação é o principal mecanismo de segurança que dispensa `--dangerously-skip-permissions`, então vale torná-la mais útil sem enfraquecê-la.

## What Changes

- Ação ao expirar configurável por ligação: **expirar** (padrão, comportamento atual) ou **seguir automaticamente**.
- "Seguir automaticamente" é recusado ao salvar quando a próxima etapa tem permissão com efeito (escrita, comandos, rede de escrita, PR). Só etapas somente leitura podem seguir sozinhas.
- Prorrogar o prazo de uma aprovação pendente (+1 h, +24 h ou data escolhida), com limite de prorrogações.
- Painel de revisão com o **resumo de efeitos**: permissões efetivas, comandos e sites liberados e espaço de trabalho da etapa que será liberada.
- Aprovação automática fica marcada no histórico da execução e da etapa.

## Capabilities

### New Capabilities
- `approval-policy`: ação ao expirar, restrição de seguir automaticamente, prorrogação de prazo e resumo de efeitos na revisão.

### Modified Capabilities
(nenhuma; estende `cascade-flow`, ainda não arquivado, por isso os requisitos entram como `ADDED`)

## Impact

- Regras: ajusta RN-S09 e acrescenta RN-S26 a RN-S29 em `docs/02 - Regras de negócio/Etapas e cascata.md`.
- Domain: value object `ApprovalPolicy` na ligação; `Approval` ganha `Extend` e decisão `AutoApproved`.
- Application: `ExtendApprovalCommand`; `ExpireApprovalsCommand` passa a decidir entre expirar e seguir; resolvedor de permissões efetivas reaproveitado de `add-step-execution`.
- API: `POST /runs/{id}/approval/extend`; resumo de efeitos no `GET` da execução.
- Frontend: editor de fluxo (campo na ligação) e painel de aprovação.
- Depende de `add-cascade-flow`, `add-step-execution` e `add-frontend`.

## Premissas

- O limite padrão de prorrogações é 3 por aprovação (configurável); decisão de produto a confirmar.
- Não há aprovação por notificação do sistema operacional nesta mudança.
