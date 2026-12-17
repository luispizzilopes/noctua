---
tipo: estrutura
plataforma: frontend
tags: [noctua, estrutura, frontend]
---
# Estrutura de Pastas — Frontend

Mesmo esqueleto do `kerdos-frontend`. Convenções adotadas na implementação:

- Cada componente fica em **pasta própria** com `X.tsx` e `X.styles.ts` (os nomes abaixo são as pastas).
- Componente usado em uma página só: `pages/<feature>/components/<X>/`; em duas ou mais: `components/common` (genéricos) ou `components/forms` (de domínio, como `RejectModal` e `TaskDetailModal`).
- Hooks planos em `hooks/`; `useFetch` e `useMutation` são a base dos hooks de leitura e de mutação.
- Tipos `*Response`/`*Payload` no service do módulo; `types/` só para o compartilhado (`automation.ts`, `run.ts`, `task.ts`, `realtime.ts`).
- `routes/router.tsx` define o `createBrowserRouter`; `AppRoutes.tsx` só renderiza o `RouterProvider`.
- Posições dos nós do fluxo ficam no `localStorage` (`noctua:flow:<automação>`): a API não as guarda.

```
noctua-frontend/src/
├── assets/
│   ├── icons/
│   └── images/
├── components/
│   ├── common/                ← Button, Input, Select, Toggle, Chip, StatusChip, Modal,
│   │                            Toast, Loading, FormError, Logo, EmptyState, Tabs
│   │   └── index.ts           ← barrel export
│   ├── forms/                 ← PermissionsField, ScheduleField, ConditionField, VariableField
│   └── layout/
│       ├── AppLayout/
│       ├── Sidebar/           ← rodapé com status do Claude e da fila
│       ├── Header/
│       └── NotificationBell/  ← dropdown do sino
├── contexts/
│   ├── ThemeContext.tsx
│   ├── RealtimeContext.tsx
│   ├── NotificationsContext.tsx
│   └── InstanceContext.tsx
├── data/
│   ├── domains.ts             ← baseURL (/api/v1) e hub (/hubs/noctua)
│   ├── navItems.ts
│   ├── actionTypes.ts         ← rótulos, ícones e permissões padrão por tipo
│   ├── triggerTypes.ts
│   ├── runStates.ts           ← rótulo + cor de cada estado
│   └── notificationTypes.ts
├── hooks/
│   ├── useAutomations.ts, useAutomation.ts, useSaveAutomation.ts, useAutomationActions.ts
│   ├── useNextOccurrences.ts, useAutomationVersions.ts
│   ├── useRuns.ts, useRun.ts, useRunLiveLog.ts, useRunActions.ts
│   ├── useBoards.ts, useBoard.ts, useBoardMutations.ts
│   ├── useTodoLists.ts, useTodoMutations.ts
│   ├── useNotifications.ts, useNotificationActions.ts
│   ├── useModelProfiles.ts, useAvailableModels.ts
│   ├── useWorkspaces.ts, useSecrets.ts, useSettings.ts
│   └── useDashboard.ts, useInstanceStatus.ts
├── pages/
│   ├── setup/                 ← primeiro acesso: colar o token local
│   ├── dashboard/
│   │   ├── DashboardPage.tsx
│   │   └── components/        ← StatCards, LiveRunCard, PendingApprovalCard, UpcomingRuns, RecentRuns
│   ├── automations/
│   │   ├── AutomationsPage.tsx
│   │   ├── components/        ← AutomationsTable, ImportModal, TemplatePickerModal
│   │   └── editor/
│   │       ├── AutomationEditorPage.tsx
│   │       └── components/    ← FlowCanvas, StepNode, LinkEdge, StepPanel, TriggersTab,
│   │                            DestinationTab, VersionsTab
│   ├── runs/
│   │   ├── RunsPage.tsx
│   │   └── components/        ← RunsTable, RunDetail, StepTimeline, LiveLog, RejectModal
│   ├── boards/
│   │   ├── BoardsPage.tsx
│   │   └── components/        ← BoardColumn, TaskCard
│   ├── todos/
│   ├── notifications/
│   ├── model-profiles/
│   └── settings/
│       └── components/        ← ClaudeAccessCard, WorkspacesCard, SecretsCard, LimitsCard, InstanceCard
├── routes/
│   ├── AppRoutes.tsx
│   ├── PrivateRoutes.tsx      ← sem token local → /setup
│   └── PublicRoutes.tsx
├── services/
│   ├── api/api.ts             ← axios + interceptor do token (noctua:token)
│   ├── realtime/hub.ts        ← conexão SignalR
│   ├── automation/automationService.ts
│   ├── run/runService.ts
│   ├── board/boardService.ts
│   ├── todo/todoService.ts
│   ├── notification/notificationService.ts
│   ├── modelProfile/modelProfileService.ts
│   ├── workspace/workspaceService.ts
│   ├── secret/secretService.ts
│   ├── settings/settingsService.ts
│   └── dashboard/dashboardService.ts
├── types/                     ← *Response e *Payload por módulo
├── utils/
│   ├── apiError.ts            ← extractApiError
│   └── formatters.ts          ← datas relativas ("amanhã às 01:00"), durações, tokens
├── globalStyle.ts
├── App.tsx
└── main.tsx
```

## Rotas
| Path | Acesso | Página |
| --- | --- | --- |
| `/setup` | público | `SetupPage` |
| `/` | privado | `DashboardPage` |
| `/automations` | privado | `AutomationsPage` |
| `/automations/new` | privado | `AutomationEditorPage` |
| `/automations/:id` | privado | `AutomationEditorPage` (abas: fluxo, gatilhos, destino, versões) |
| `/runs` e `/runs/:id` | privado | `RunsPage` |
| `/boards/:id?` | privado | `BoardsPage` |
| `/todos/:id?` | privado | `TodosPage` |
| `/notifications` | privado | `NotificationsPage` |
| `/model-profiles` | privado | `ModelProfilesPage` |
| `/settings` | privado | `SettingsPage` |
