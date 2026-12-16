---
tipo: principio
tags: [noctua, principios, ddd]
---
# DDD e Módulos de Domínio

## Agregados
| Agregado | Contém | Invariantes principais |
| --- | --- | --- |
| `Automation` | Steps, StepLinks, Triggers, Variables, Versions | Ativação válida (RN-A05), grafo sem laços (RN-S16), nova versão a cada alteração (RN-A08) |
| `Run` | StepRuns, ItemRuns, Approvals, Artifacts | Transições válidas de estado, limite de refazer (RN-S25), versão fixa da automação (RN-A09) |
| `Board` | Columns, Cards | Cartão movido manualmente não é mais movido pelo sistema (RN-K09) |
| `TodoList` | TodoItems | — |
| `Notification` | Actions | Alta prioridade não desligável (RN-N06) |
| `ModelProfile` | — | Reserva diferente do principal |
| `Workspace` | — | Caminho não sensível (RN-P02) |
| `Secret` | — | Valor só cifrado |
| `InstanceSettings` | — | Limites mínimos (RN-G03) |

## Referências entre agregados
- Sempre **por id** (`AutomationId`, `BoardId`), nunca por navegação — como no Kerdos.
- `Run` guarda `AutomationId` + `AutomationVersionNumber`; o grafo é lido do snapshot daquela versão.
- Destino é um value object `DestinationRef(Kind: Board|Todo, Id, ColumnByState?)`.

## Eventos de domínio → reações
| Evento | Handler | Efeito |
| --- | --- | --- |
| `RunStateChanged` | `PublishRunStateHandler` | SignalR |
| `ApprovalRequested` | `CreateApprovalTaskHandler`, `NotifyApprovalHandler` | Cartão + notificação (RN-K06) |
| `RunFinished` | `DeliverRunResultHandler` | Cria/atualiza tarefa conforme modo (RN-E03, RN-K10) |
| `RunFinished` (Falhou) | `TrackFailureStreakHandler` | Suspende após 5 (RN-E07) |
| `ActionBlocked` | `NotifyBlockedActionHandler` | Notificação (RN-P05) |
| `AutomationSuspended` | `NotifySuspendedHandler` | Notificação |

Observer via `DomainEventsPublishInterceptor`, igual ao Kerdos.
