---
tipo: estrutura
plataforma: frontend
tags: [noctua, estrutura, frontend]
atualizado: 2026-12-19
---
# Estrutura de Pastas — Frontend

Mesmo esqueleto do `kerdos-frontend`. Convenções adotadas na implementação:

- Cada componente fica em **pasta própria** com `X.tsx` e `X.styles.ts` (os nomes abaixo são as pastas).
- Componente usado em uma página só: `pages/<feature>/components/<X>/`; em duas ou mais: `components/common` (genéricos) ou `components/forms` (de domínio, como `RejectModal` e `TaskDetailModal`).
- Hooks planos em `hooks/`; `useFetch` e `useMutation` são a base dos hooks de leitura e de mutação.
- Tipos `*Response`/`*Payload` no service do módulo; `types/` só para o compartilhado (`automation.ts`, `run.ts`, `task.ts`, `pagination.ts`, `realtime.ts`).
- `routes/router.tsx` define o `createBrowserRouter`; `AppRoutes.tsx` só renderiza o `RouterProvider`.
- Posições dos nós do fluxo ficam no `localStorage` (`noctua:flow:<automação>`): a API não as guarda (`useFlowPositions`).
- Testes ficam ao lado do arquivo (`X.test.ts(x)`); `test/` tem o `setup.ts` e o `fakeHub.ts` (hub SignalR falso).

```
noctua-frontend/
├── public/                    ← favicon e ícones
├── src/
│   ├── components/
│   │   ├── common/            ← Button, Card, Chip, StatusChip, ConfirmDialog, EmptyState, ErrorBoundary,
│   │   │                        FormError, Input, Layout, Loading, Logo, Modal, OwlMark, PageHeader,
│   │   │                        ProgressBar, CollectionRail (lista lateral de listas e quadros),
│   │   │                        Select, Table, Tabs, TagsInput, Textarea, Toast, Toggle
│   │   │   └── index.ts       ← barrel export
│   │   ├── forms/             ← AutomationSummary, RejectModal, TaskDetailModal, WorkspaceFormModal
│   │   └── layout/            ← AppLayout, Sidebar (lista simples de páginas; recolhível no desktop e gaveta
│   │                            no celular, abaixo de 860 px), Header, NotificationBell, ConnectionBanner
│   ├── contexts/              ← ThemeContext, InstanceContext, NotificationsContext, RealtimeContext
│   ├── data/                  ← domains (baseURL /api/v1 e hub /hubs/noctua), navItems, actionTypes,
│   │                            triggerTypes, automationStatus, runStates, taskStates,
│   │                            notificationTypes, emailLabels
│   ├── hooks/                 ← um por funcionalidade (ver abaixo)
│   ├── pages/
│   │   ├── setup/             ← primeiro acesso, sem token local
│   │   ├── dashboard/         ← components: StatCards, PendingApprovals
│   │   ├── automations/
│   │   │   ├── AutomationsPage.tsx
│   │   │   ├── components/    ← AutomationsTable, ImportModal, TemplatePickerModal, PauseDialog,
│   │   │   │                    DeleteAutomationDialog, ProblemsModal
│   │   │   └── editor/
│   │   │       ├── AutomationEditorPage.tsx
│   │   │       └── components/ ← GeneralTab, FlowTab, TriggersTab, DestinationTab, VersionsTab,
│   │   │                         StepNode, LinkEdge, StepPanel, LinkPanel, PendenciesBanner
│   │   ├── assistant/         ← components: HistoryMenu, MessageList, ProposalStatus, Composer, ProposalReview, PathRequestCard
│   │   ├── runs/              ← components: RunsTable, RunDetail, StepTimeline (detalhada),
│   │   │                        StepTimelineSimple (simplificada), TimelineViewSwitch, LiveLog,
│   │   │                        ApprovalPanel, ResultPanel
│   │   ├── boards/            ← components: BoardColumn, TaskCard, NameDialog
│   │   ├── todos/             ← "Listas"; components: ListHeader, TodoItemRow (a fazer e concluído), DoneSection
│   │   ├── notifications/     ← components: NotificationItem
│   │   ├── model-profiles/    ← components: ModelProfileFormModal
│   │   ├── workspaces/        ← components: WorkspacesCard
│   │   ├── secrets/           ← components: SecretsCard
│   │   ├── email/             ← components: EmailAccountsCard, EmailTemplatesCard
│   │   ├── settings/          ← components: ClaudeAccessCard, LimitsCard, InstanceCard
│   │   └── notfound/
│   ├── routes/                ← router.tsx, AppRoutes, PrivateRoutes (sem token local → /setup), PublicRoutes
│   ├── services/
│   │   ├── api/api.ts         ← axios + interceptor do token (noctua:token)
│   │   ├── realtime/hub.ts    ← conexão SignalR
│   │   └── <módulo>/<módulo>Service.ts
│   │                            ← assistant, automation (+ automationNotification), board, dashboard,
│   │                              email, instance, modelProfile, notification, portability, run,
│   │                              secret, settings, task, todo, workspace
│   ├── types/
│   ├── utils/                 ← apiError (extractApiError), formatters, flowGraph, automationDraft,
│   │                            fieldMentions, instructionReferences, kanban, notificationLink,
│   │                            pathExample, runLog
│   ├── test/                  ← setup.ts, fakeHub.ts
│   ├── globalStyle.ts
│   ├── App.tsx
│   └── main.tsx
├── .env.example               ← NOCTUA_BACKEND_URL (alvo do proxy do Vite)
├── vite.config.ts             ← proxy de /api e /hubs (changeOrigin)
└── vitest.config.ts
```

## Hooks
| Área | Hooks |
| --- | --- |
| Base | `useFetch`, `useMutation` |
| Automações | `useAutomations`, `useAutomation`, `useAutomationEditor`, `useAutomationVersions`, `useAutomationNotifications`, `useFlowPositions`, `usePortability` |
| Assistente | `useAssistantChat`, `useAssistantConversations` |
| Execuções | `useRuns`, `useRunLiveLog`, `useTimelineView` (versão da linha do tempo, salva em `noctua:run-timeline`) |
| Kanban e Listas | `useBoards`, `useBoard`, `useKanbanDrag`, `useTodoLists`, `useTodoList`, `useTodoSummaries` (progresso de cada lista), `useTaskActions` |
| Notificações e painel | `useNotifications`, `useDashboard` |
| Configuração | `useSettings`, `useModelProfiles`, `useWorkspaces`, `useSecrets`, `useEmail` |
| Instância | `useSetup`, `useInstanceActions` |
| Interface | `useMediaQuery` (largura em que o menu vira gaveta) |

## Rotas
| Path | Acesso | Página |
| --- | --- | --- |
| `/setup` | público | `SetupPage` |
| `/` | privado | `DashboardPage` |
| `/automations` | privado | `AutomationsPage` |
| `/automations/new` | privado | `AutomationEditorPage` |
| `/automations/:id` | privado | `AutomationEditorPage` (abas: geral, fluxo, gatilhos, destino, versões) |
| `/assistant/:conversationId?` | privado | `AssistantPage` (chat com o histórico de conversas gravadas numa gaveta à direita; `?automation=<id>` começa uma edição) |
| `/automations/assistant`, `/automations/:id/assistant` | privado | redirecionam para `/assistant` (RN-I20) |
| `/runs` e `/runs/:id` | privado | `RunsPage` |
| `/boards/:id?` | privado | `BoardsPage` |
| `/todos/:id?` | privado | `TodosPage` ("Listas") |
| `/notifications` | privado | `NotificationsPage` |
| `/model-profiles` | privado | `ModelProfilesPage` |
| `/workspaces` | privado | `WorkspacesPage` |
| `/email` | privado | `EmailPage` |
| `/secrets` | privado | `SecretsPage` |
| `/settings` | privado | `SettingsPage` |
| `*` | privado | `NotFoundPage` |
