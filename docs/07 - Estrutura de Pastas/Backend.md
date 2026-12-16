---
tipo: estrutura
plataforma: backend
tags: [noctua, estrutura, backend]
---
# Estrutura de Pastas — Backend

## BuildingBlocks
```
ExtendFile.Noctua.BuildingBlocks/
├── Common/
│   ├── Class/
│   │   ├── Base/Entity<TId>
│   │   ├── AggregateRoot/AggregateRoot<TId>
│   │   └── ValueObject/ValueObject
│   └── Interfaces/Events/  (IDomainEvent, IHasDomainEvent)
└── Pagination/  (PaginedResult<T>, PaginationParams)
```

## Domain
```
ExtendFile.Noctua.Domain/
├── Modules/
│   ├── Automation/
│   │   ├── Aggregates/        ← Automation (raiz)
│   │   ├── Entities/          ← Step, StepLink, Trigger, AutomationVersion
│   │   ├── ValueObjects/      ← AutomationId, StepId, Instruction, Variable, Condition,
│   │   │                        PermissionSet, OutputSchema, RepeatSettings, Schedule, DestinationRef
│   │   ├── Services/          ← FlowGraphValidator (RN-S16), ChainCycleDetector (RN-S11),
│   │   │                        NextStepResolver, ScheduleCalculator
│   │   ├── Events/            ← AutomationActivated, AutomationPaused, AutomationSuspended…
│   │   ├── Enums/             ← AutomationStatus, ActionType, TriggerType, MissedRunPolicy,
│   │   │                        OverlapPolicy, TaskCreationMode, QueuePriority
│   │   ├── Constants/         ← AutomationErrors, Defaults (RN-G03, RN-S18…)
│   │   └── Filters/
│   ├── Execution/
│   │   ├── Aggregates/        ← Run (máquina de estados)
│   │   ├── Entities/          ← StepRun, ItemRun, Approval, Artifact
│   │   ├── ValueObjects/      ← RunId, StepResult, Usage, FailureKind, BlockedAction
│   │   ├── Events/            ← RunQueued, RunStarted, StepCompleted, ApprovalRequested,
│   │   │                        ActionBlocked, RunFinished, AutomationFailureThresholdReached
│   │   ├── Enums/             ← RunState, StepRunState, RejectionMode
│   │   └── Constants/         ← RunErrors
│   ├── Board/
│   │   ├── Aggregates/        ← Board
│   │   ├── Entities/          ← Column, Card
│   │   └── Events/            ← CardCreated, CardMoved
│   ├── Todo/
│   │   ├── Aggregates/        ← TodoList
│   │   └── Entities/          ← TodoItem
│   ├── Notification/
│   │   ├── Aggregates/        ← Notification
│   │   ├── ValueObjects/      ← NotificationAction
│   │   └── Enums/             ← NotificationType, NotificationPriority
│   ├── ModelProfile/
│   │   └── Aggregates/        ← ModelProfile
│   ├── Workspace/
│   │   ├── Aggregates/        ← Workspace
│   │   └── Services/          ← SensitivePathPolicy (RN-P02)
│   ├── Secret/
│   │   └── Aggregates/        ← Secret
│   └── Settings/
│       └── Aggregates/        ← InstanceSettings (fuso, limites, silêncio, resumo)
├── Interfaces/
│   ├── Repositories/          ← IAutomationRepository, IRunRepository, IBoardRepository,
│   │                            ITodoListRepository, INotificationRepository,
│   │                            IModelProfileRepository, IWorkspaceRepository,
│   │                            ISecretRepository, IInstanceSettingsRepository
│   ├── Services/              ← IClaudeCodeRunner, IGitService, IRunLogStore,
│   │                            ISecretProtector, IClock, IWorkspaceLock
│   ├── Logger/                ← ILoggerManager
│   └── UnitOfWork/            ← IUnitOfWork
└── Exceptions/
```

## Application
```
ExtendFile.Noctua.Application/
├── Modules/
│   └── <Módulo>/              ← Automation, Execution, Board, Todo, Notification,
│       │                        ModelProfile, Workspace, Secret, Settings, Dashboard, Instance
│       ├── Commands/<Ação>/   ← <Ação>Command, <Ação>CommandHandler, <Ação>CommandValidator
│       ├── Queries/<Ação>/    ← <Ação>Query, <Ação>QueryHandler
│       ├── UseCases/<Ação>/   ← <Ação>UseCase
│       ├── Requests/
│       ├── Responses/
│       └── EventHandlers/
├── Services/
│   └── Execution/
│       ├── Pipeline/          ← StepExecutionPipeline + passos (ver [[Motor de Execução]])
│       ├── Conditions/        ← IConditionEvaluator: Status, Field, NaturalLanguage
│       ├── ActionTypes/       ← IActionTypeStrategy por ActionType (permissões e retorno padrão)
│       ├── Destinations/      ← ITaskDestination: KanbanDestination, TodoDestination
│       ├── TaskModes/         ← ITaskCreationStrategy por TaskCreationMode (RN-K04 a RN-K06)
│       └── Templating/        ← InstructionRenderer ({variaveis}, {item}, {etapas.x})
├── Behaviors/
│   ├── ValidationBehavior.cs
│   ├── LoggingBehavior.cs
│   └── RetryOnConcurrencyBehavior.cs
├── Interfaces/
│   ├── UseCases/IUseCase.cs
│   ├── Queue/IRunQueue.cs
│   ├── Realtime/IRealtimeNotifier.cs
│   └── Notifications/IOsNotifier.cs
└── Common/Responses/
```

### Comandos e consultas principais
| Módulo | Commands | Queries |
| --- | --- | --- |
| Automation | Create, Update, Activate, Pause, Archive, Delete, Duplicate, RestoreVersion, Import, RunNow | List, Get, GetNextOccurrences, ListVersions, DiffVersions, Export |
| Execution | EnqueueDueRuns, AdvanceRun, CancelRun, ApproveStep, RejectStep, RerunRun, RecoverInterruptedRuns, ExpireApprovals | List, Get, GetLog |
| Board / Todo | CreateBoard, AddColumn, MoveCard, CreateCard · CreateTodoList, AddItem, ToggleItem | GetBoard, ListBoards · GetTodoList |
| Notification | MarkRead, MarkAllRead, ResolveAction, Mute, BuildDigest | List, GetUnreadCount |
| ModelProfile / Workspace / Secret / Settings | Create, Update, Delete… | List, Get, ListAvailableModels |
| Dashboard / Instance | — | GetDashboard, GetUsage, GetInstanceStatus |

## Infrastructure
```
ExtendFile.Noctua.Infrastructure/
├── Context/AppDbContext.cs    ← SQLite
├── Configuration/             ← IEntityTypeConfiguration por agregado
├── Repositories/
├── UnitOfWork/
├── Interceptor/DomainEventsPublishInterceptor.cs
├── Migrations/
├── Services/
│   ├── ClaudeCode/            ← ClaudeCodeCliRunner, ClaudeCommandBuilder, StreamJsonParser,
│   │                            ClaudeErrorClassifier, ClaudeEnvironmentProbe
│   ├── Git/                   ← GitCliService, WorktreeManager, GhCliService
│   ├── Logs/                  ← FileRunLogStore (.jsonl)
│   ├── Secrets/               ← DataProtectionSecretProtector
│   ├── Locks/                 ← InMemoryWorkspaceLock
│   ├── Notifications/         ← MacOsNotifier, LinuxNotifier (RN-N11)
│   └── Clock/SystemClock.cs
├── Queue/ChannelRunQueue.cs
├── Logger/
├── Settings/NoctuaPaths.cs    ← ~/.noctua (ou NOCTUA_HOME)
└── Extensions/
```

## BackgroundJobs
```
ExtendFile.Noctua.BackgroundJobs/Jobs/
├── SchedulerJob.cs            ← 30 s → EnqueueDueRunsCommand
├── RunWorkerJob.cs            ← consome IRunQueue → AdvanceRunCommand
├── StartupRecoveryJob.cs      ← uma vez ao iniciar → RecoverInterruptedRunsCommand
├── ApprovalExpirationJob.cs   ← 1 min → ExpireApprovalsCommand
├── NotificationDigestJob.cs   ← 1 min → BuildDigestCommand
└── RetentionCleanupJob.cs     ← 1 h → CleanupRetentionCommand
```
Mesmo formato do `ExpireCoupleInvitesJob` do Kerdos: `BackgroundService` + `IServiceScopeFactory` + loop com `Task.Delay`, **sem regra de negócio** (só `IMediator.Send`).

## CrossCutting
```
ExtendFile.Noctua.CrossCutting/IoC/
├── Application/   ← MediatR, behaviors, validators, use cases, estratégias
└── Infrastructure/← DbContext, repositórios, UoW, serviços, fila
```

## Presentation
```
ExtendFile.Noctua.Presentation/
├── Controllers/V1/            ← AutomationController, RunController, BoardController, TodoController,
│                                NotificationController, ModelProfileController, WorkspaceController,
│                                SecretController, SettingsController, DashboardController, InstanceController
├── Hubs/NoctuaHub.cs + SignalRRealtimeNotifier.cs
├── Auth/LocalTokenAuthenticationHandler.cs
├── Middlewares/ErrorMiddleware.cs, HostGuardMiddleware.cs
├── Extensions/ActionResultExtension.cs (.ToActionResult)
├── Swagger/
├── Settings/
├── wwwroot/                   ← build do frontend (gerado, fora do git)
└── Program.cs                 ← Kestrel em 127.0.0.1:15000, fallback SPA
```

## Tests
```
ExtendFile.Noctua.Tests/
├── Domain/          ← agregados e serviços de domínio (Run, Automation, NextStepResolver…)
├── Application/     ← behaviors, pipeline de etapa, estratégias
├── Infrastructure/  ← ClaudeCodeCliRunner com CLI falso, git em repo temporário
├── Integration/     ← TestServer + SQLite real em arquivo temporário
└── TestFactories.cs
```
