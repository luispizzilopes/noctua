---
tipo: principio
tags: [noctua, principios, convencoes]
---
# Convenções de Código

## Backend (iguais ao Kerdos)
| Artefato | Convenção | Exemplo |
| --- | --- | --- |
| Command | `<Ação><Módulo>Command` | `ActivateAutomationCommand` |
| Handler | `<Ação><Módulo>CommandHandler` | `ActivateAutomationCommandHandler` |
| Validator | `<Ação><Módulo>CommandValidator` | `CreateAutomationCommandValidator` |
| UseCase | `<Ação><Módulo>UseCase` | `ApproveStepUseCase` |
| Query | `<Ação><Módulo>Query` | `GetRunQuery` |
| Repositório | `I<Agregado>Repository` / `<Agregado>Repository` | `IRunRepository` |
| Job | `<Ação>Job` | `SchedulerJob` |
| Estratégia | `<Variante><Papel>` | `FieldConditionEvaluator`, `KanbanDestination` |
| Erros | `<Módulo>Errors.<Caso>` | `RunErrors.InvalidTransition` |

- Mensagens de validação e erro em **português**.
- Datas em UTC no banco; conversão para o fuso da instância só na borda (RN-G01).
- Nada de `DateTime.Now`: sempre `IClock`.

## Frontend (iguais ao Kerdos)
| Artefato | Convenção | Exemplo |
| --- | --- | --- |
| Componente | PascalCase + `.styles.ts` | `StepNode.tsx`, `StepNode.styles.ts` |
| Hook | `use<Feature>` | `useRunLiveLog` |
| Service | `<domínio>Service` | `automationService` |
| Tipos | `*Response`, `*Payload` | `RunResponse`, `CreateAutomationPayload` |
| localStorage | prefixo `noctua:` | `noctua:token`, `noctua:theme` |

## Git
- Branches criadas pelo Noctua: `noctua/<automação>/<data>[-<item>]` (RN-P06, RN-S21).
- Branches do próprio projeto: `feat/`, `fix/`, `docs/`.
