---
tipo: estrutura
plataforma: backend
tags: [noctua, estrutura, backend]
atualizado: 2026-12-19
---
# Estrutura de Pastas — Backend

Cada projeto `ExtendFile.Noctua.*` segue a mesma regra: dependências sempre para dentro (ver [[Backend - Camadas]]). Os módulos de `Domain` e `Application` têm os mesmos nomes, com exceção de `AutomationAssistant`, `DataRetention`, `Dashboard` e `Portability`, que só existem na `Application`, e de `Claude` e `Shared`, que só existem no `Domain`.

## BuildingBlocks
```
ExtendFile.Noctua.BuildingBlocks/
├── Common/
│   ├── Class/
│   │   ├── Base/Entity<TId>
│   │   ├── AggregateRoot/AggregateRoot<TId>   ← com Version (concorrência otimista)
│   │   └── ValueObject/ValueObject
│   └── Interfaces/Events/  (IDomainEvent, IHasDomainEvent)
└── Pagination/  (PaginedResult<T>, PaginationParams)
```

## Domain
```
ExtendFile.Noctua.Domain/
├── Modules/
│   ├── Automation/     ← Aggregates (Automation, em partes: Activation, Authoring, Budget,
│   │                     Notifications, Pendencies, Scheduling), Entities (Step, StepLink, Trigger,
│   │                     AutomationVersion, AutomationPendency, AutomationTag, EntryColumn),
│   │                     Documents (AutomationDocument), Contexts, Enums, ValueObjects, Constants,
│   │                     Services (FlowGraphValidator, ChainCycleDetector, ScheduleCalculator,
│   │                     TriggerValidator, ActionTypeCatalog, AutomationDiff, AutomationSnapshots…)
│   ├── Execution/      ← Aggregates (Run, RunTaskLink), Entities (StepRun, cascata), Events (RunQueued…),
│   │                     Enums, ValueObjects, Constants, Services (NextStepResolver, IStepExecutor,
│   │                     MissedRunPlanner, RunBackoff, RunResultAssembler, ConditionEvaluators…)
│   ├── Board/          ← Board, BoardColumn, Card · Events · Services (CardPlacementPolicy)
│   ├── Todo/           ← TodoList, TodoItem · Enums · Events
│   ├── Notification/   ← Notification · Enums · Services (NotificationCatalog)
│   ├── ModelProfile/   ← ModelProfile · ValueObjects · Services (ModelProfileResolver)
│   ├── Workspace/      ← Workspace · Enums · Services (SensitivePathPolicy, RN-P02)
│   ├── Secret/         ← Secret · Services (SecretReferences)
│   ├── Email/          ← EmailAccount, EmailTemplate, AutomationEmail · Services (EmailRenderer,
│   │                     EmailHtmlSanitizer, EmailAddress)
│   ├── Settings/       ← InstanceSettings (fuso, limites, silêncio, resumo) · Enums · Events · ValueObjects
│   ├── Instance/       ← AccessToken · Events
│   ├── Claude/         ← ClaudeInvocation, ClaudeEvent, ClaudeFailure, ClaudeEnvironmentStatus,
│   │                     ClaudeModelName · enums de acesso, esforço, permissão e tipo de falha
│   └── Shared/         ← FractionalPosition, TaskDedup, enums e value objects comuns
├── Interfaces/
│   ├── Repositories/<Módulo>/ ← I<Agregado>Repository (Automation, Run, Board, Card, Todo, Notification,
│   │                            ModelProfile, Workspace, Secret, InstanceSettings, AccessToken, e-mail…)
│   ├── Services/              ← IClaudeCodeRunner, IGitService, IWorktreeManager, IRunLogStore, IRunQueue,
│   │                            IWorkspaceLock, IRunCancellationRegistry, IRunScratch, IClock,
│   │                            ISecretProtector, ISecretResolver, ISecretMasker, IEmailSender,
│   │                            IOsNotifier, IPathResolver, IFolderPicker, IPlatformInfo,
│   │                            IInstanceSettingsCache, IInstanceTimeZoneProvider, IClaudeUsageStore,
│   │                            IAccessTokenGenerator, verificadores de uso (I*UsageChecker)…
│   ├── Logger/                ← ILoggerManager
│   └── UnitOfWork/            ← IUnitOfWork
└── Exceptions/
```

## Application
```
ExtendFile.Noctua.Application/
├── Modules/
│   └── <Módulo>/              ← Automation, AutomationAssistant, Board, Dashboard, DataRetention, Email,
│       │                        Execution, Instance, ModelProfile, Notification, Portability, Secret,
│       │                        Settings, Todo, Workspace
│       ├── Commands/<Ação>/   ← <Ação>Command, <Ação>CommandHandler, <Ação>CommandValidator
│       ├── Queries/<Ação>/    ← <Ação>Query, <Ação>QueryHandler
│       ├── UseCases/<Ação>/   ← <Ação>UseCase
│       ├── Requests/ · Responses/ · EventHandlers/ · Services/
│       └── (por módulo) Pipeline/, Conditions/, Delivery/, Tasks/ em Execution;
│           Format/ em Portability; Templates/ em Automation; Constants/ em AutomationAssistant
├── Behaviors/                 ← ValidationBehavior, LoggingBehavior, RetryOnConcurrencyBehavior
├── Interfaces/
│   ├── UseCases/IUseCase.cs
│   └── Realtime/IRealtimeNotifier.cs
└── Common/
```

Pontos de `Execution`:
- `Pipeline/`: `StepExecutionPipeline` e seus passos em `Steps/` (`ResolveModelProfileStep`, `ResolvePermissionsStep`, `PrepareWorkspaceStep`, `RenderInstructionStep`, `SendEmailStep`, `SendHttpStep`, `InvokeClaudeStep`, `ValidateOutputStep`, `CollectArtifactsStep`). Ver [[Motor de Execução]].
- `Conditions/`: avaliação de condições, inclusive em linguagem natural.
- `Delivery/`: entrega do resultado como tarefas (`TaskDestinations`, `TaskCreationStrategies`, `TaskDeliveryService`).
- `Services/`: `RunAdmissionService`, `RunDefinitionLoader`, `RunCancellationService`, `QueueStatusProvider`.

### Comandos e consultas
| Módulo | Commands | Queries |
| --- | --- | --- |
| Automation | Create, CreateFromTemplate, Update, Activate, Pause, Resume, Archive, Unarchive, Delete, Duplicate, RestoreVersion | List, Get, GetNextOccurrences, ListVersions, DiffVersions, ListTemplates |
| AutomationAssistant | Conversations (CreateConversation, RenameConversation, DeleteConversation, SendConversationMessage, ValidateConversationPath, RemoveConversationPath, DiscardProposal, ApplyProposal; queries ListConversations, GetConversation) | — |
| Portability | AnalyzeImport, ConfirmImport, ResolvePendency | ExportPackage |
| Execution | RunNow, RunTest, EnqueueDueRuns, AdvanceRun, WakeWaitingRuns, CancelRun, ApproveStep, RejectStep, RerunRun, RecoverInterruptedRuns, ExpireApprovals, ReprocessDeliveries | ListRuns, GetRun, GetRunLog, GetRunResult, GetQueueStatus, GetRunConcurrencyLimit |
| Board | CreateBoard, RenameBoard, DeleteBoard, AddColumn, RenameColumn, ReorderColumns, RemoveColumn, CreateCard, UpdateCard, MoveCard, ArchiveCard, DeleteCard | ListBoards, GetBoard, ListCards, GetCard |
| Todo | CreateTodoList, DeleteTodoList, AddTodoItem, UpdateTodoItem, ToggleTodoItem, ReorderTodoItem, DeleteTodoItem | ListTodoLists, GetTodoList, ListTodoItems |
| Notification | MarkNotificationRead, MarkAllNotificationsRead, ResolveNotificationAction, MuteAutomationNotifications, UpdateNotificationPreferences, BuildDigest | ListNotifications, GetUnreadCount, GetNotificationSettings |
| Email | contas, modelos e e-mail por automação (`EmailAccountCommands`, `EmailTemplateCommands`, `AutomationEmailCommands`) | `EmailQueries` |
| ModelProfile | Create, Update, Delete, SetDefault | List, Get, GetSuggestedModels |
| Workspace | Create, Update, Delete | List, Get, InspectWorkspacePath, PickWorkspaceFolder |
| Secret | Create, Update, Delete | List, Get |
| Settings | UpdateSettings | GetSettings |
| Instance | SetupInstance, RotateAccessToken, ResetAccessToken, RefreshClaudeUsage, TestClaudeModel | GetInstanceStatus, GetPublicInstanceStatus, GetInstanceHealth, GetClaudeUsage, GetGitProfile, ValidateAccessToken |
| Dashboard | — | GetDashboard, GetUsage |
| DataRetention | CleanupRetention (chamado pelo `RetentionCleanupJob`) | — |

## Infrastructure
```
ExtendFile.Noctua.Infrastructure/
├── Context/               ← AppDbContext (SQLite), DatabaseInitializer, Conventions/
├── Configuration/<Módulo>/← IEntityTypeConfiguration por agregado
├── Repositories/<Módulo>/
├── UnitOfWork/
├── Interceptor/           ← DomainEventsPublishInterceptor, DomainEventsBuffer
├── Migrations/
├── Services/
│   ├── ClaudeCode/        ← ClaudeCodeCliRunner, ClaudeCommandBuilder, StreamJsonParser,
│   │                        ClaudeErrorClassifier, ClaudeEnvironmentProbe, ClaudeUsageStore…
│   ├── Git/               ← GitCliService, WorktreeManager, GhCliService
│   ├── Execution/         ← ChannelRunQueue, FileRunLogStore (.jsonl), InMemoryWorkspaceLock,
│   │                        RunCancellationRegistry, RunScratch, ExecutableLocator, PlatformInfo
│   ├── Secrets/           ← DataProtectionSecretProtector, SecretMasker(Factory), SecretResolver
│   ├── Email/             ← MailKitEmailSender
│   ├── Notifications/     ← OsNotifiers (MacOsNotifier, LinuxNotifier, WindowsNotifier, NullOsNotifier),
│   │                        ServiceRegistrationDetector
│   ├── Paths/             ← PathResolver, FolderPickerService
│   ├── Security/          ← AccessTokenGenerator
│   ├── Settings/          ← InstanceSettingsCache
│   ├── Usage/             ← verificadores de uso (automações que referenciam um recurso)
│   └── Clock/SystemClock.cs
├── Logger/
├── Settings/NoctuaPaths.cs  ← ~/.noctua (ou NOCTUA_HOME)
└── Extensions/
```

## BackgroundJobs
```
ExtendFile.Noctua.BackgroundJobs/
├── BackgroundJobsSettings.cs  ← seção Jobs: liga/desliga e intervalos
└── Execution/
    ├── SchedulerJob.cs            ← 30 s → EnqueueDueRunsCommand
    ├── RunWorkerJob.cs            ← consome IRunQueue → AdvanceRunCommand
    ├── StartupRecoveryJob.cs      ← uma vez ao iniciar → RecoverInterruptedRunsCommand
    ├── ApprovalExpirationJob.cs   ← 1 min → ExpireApprovalsCommand
    ├── NotificationDigestJob.cs   ← 1 min → BuildDigestCommand
    └── RetentionCleanupJob.cs     ← 1 h → CleanupRetention
```
Mesmo formato do `ExpireCoupleInvitesJob` do Kerdos: `BackgroundService` + `IServiceScopeFactory` + loop com `Task.Delay`, **sem regra de negócio** (só `IMediator.Send`).

## CrossCutting
```
ExtendFile.Noctua.CrossCutting/IoC/
├── Application/       ← MediatR, behaviors, validators, use cases
├── BackgroundJobs/    ← registro dos jobs
└── Infrastructure/    ← DbContext, repositórios, UoW, serviços, fila
```

## Presentation
```
ExtendFile.Noctua.Presentation/
├── Controllers/V1/   ← Automation, AutomationAssistant, AutomationEmail, Board, Dashboard, EmailAccount,
│                       EmailTemplate, Instance, ModelProfile, Notification, Portability, Run, Secret,
│                       Settings, Task, Todo, Workspace
├── Hubs/             ← NoctuaHub (/hubs/noctua), SignalRRealtimeNotifier, HubConnectionTracker
├── Auth/             ← LocalTokenAuthenticationHandler
├── Filters/          ← LocalOriginOnlyAttribute
├── Middlewares/      ← ErrorMiddleware, HostGuardMiddleware
├── Extensions/       ← ActionResultExtension (.ToActionResult), ProblemDetailsFactory, pipeline
├── CommandLine/      ← --reset-token
├── Serialization/ · Settings/ · Swagger/ (só em Development)
├── wwwroot/          ← build do frontend (gerado, fora do git)
└── Program.cs        ← Kestrel em 127.0.0.1:15000, fallback SPA (index.html)
```

## Tests
```
ExtendFile.Noctua.Tests/
├── Domain/           ← agregados e serviços de domínio (Run, Automation, NextStepResolver, SensitivePathPolicy…)
├── Application/      ← behaviors, validators, assistente, execução
├── Infrastructure/   ← ClaudeCodeCliRunner com CLI falso, git em repositório temporário, persistência
├── Integration/      ← API completa (NoctuaWebApplicationFactory) + SQLite real em arquivo temporário
├── Fixtures/         ← ClaudeCode (stream-json) e Portability
├── Support/          ← FakeClaude, FakeGh, FakeCliInstaller, TempDirectory, TestEndpoints, helpers
└── TestFactories.cs

ExtendFile.Noctua.Tests.FakeCli/   ← executável do CLI falso (claude e gh), copiado para a saída dos testes
```
