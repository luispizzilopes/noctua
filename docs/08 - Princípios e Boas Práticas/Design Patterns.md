---
tipo: principio
tags: [noctua, principios, patterns]
---
# Design Patterns

Os padrões do Kerdos continuam valendo; os novos surgem das necessidades do motor de execução.

## Herdados do Kerdos
| Padrão | Onde |
| --- | --- |
| CQRS + Mediator | MediatR em toda operação — [[CQRS com MediatR]] |
| Handler fino → UseCase | `Application/Modules/*/UseCases` |
| Repository + Unit of Work | `IUnitOfWork` nos UseCases, nunca repositório direto |
| Result (ErrorOr) | Erros de negócio sem exceção — [[Tratamento de Erros]] |
| Domain Events / Observer | `DomainEventsPublishInterceptor` → EventHandlers |
| Pipeline Behaviors | Validation, Logging, RetryOnConcurrency |
| DTOs Request/Response | Nunca expor entidades |

## Novos no Noctua
| Padrão | Onde | Por quê |
| --- | --- | --- |
| **State** | `Run` com `RunState` e métodos de transição | Muitos estados e transições guardadas (ver [[Motor de Execução]]) |
| **Chain of Responsibility** | `StepExecutionPipeline` e seus passos | Cada preparação de etapa é isolada e testável |
| **Strategy** | `IActionTypeStrategy`, `IConditionEvaluator`, `ITaskDestination`, `ITaskCreationStrategy`, `IScheduleStrategy` por tipo de gatilho, `ClaudeErrorClassifier` | Novos tipos sem alterar os existentes (Open/Closed) |
| **Adapter** | `ClaudeCodeCliRunner`, `GitCliService`, `GhCliService`, `MacOsNotifier` | Isolar ferramentas externas atrás de interfaces |
| **Builder** | `ClaudeCommandBuilder`, `TestFactories` | Argumentos do CLI montados de forma legível e validada |
| **Interpreter / Template** | `InstructionRenderer` | `{variaveis}`, `{item}`, `{etapas.x.y}`, `{segredos.X}` |
| **Memento** | `AutomationVersion` com snapshot JSON | Restaurar versão e executar sempre a versão fixada (RN-A08 a RN-A10) |
| **Producer/Consumer** | `SchedulerJob` → `ChannelRunQueue` → `RunWorkerJob` | Concorrência e prioridade da fila (RN-L01 a RN-L04) |
| **Specification** | Filtros de repositório (`RunFilter`, `AutomationFilter`) e regras de elegibilidade de gatilho | Consultas reutilizáveis |

## Regra de ouro
Um tipo novo de ação, gatilho, condição ou destino = **uma classe nova** registrada no IoC. Se for preciso editar um `switch` existente, o padrão foi quebrado.
