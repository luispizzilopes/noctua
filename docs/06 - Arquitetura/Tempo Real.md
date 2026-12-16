---
tipo: arquitetura
tags: [noctua, arquitetura, signalr]
---
# Tempo Real

Um hub SignalR (`/hubs/noctua`) empurra para a interface tudo que muda sem ação do usuário.

| Evento do hub | Origem | Usado em |
| --- | --- | --- |
| `RunStateChanged` | EventHandler de eventos do `Run` | Painel, Execuções, cartões |
| `RunLogAppended` | `InvokeClaudeStep` | Log ao vivo (RN-E01) |
| `NotificationCreated` / `NotificationsRead` | Módulo Notification | Sino, central, avisos na tela (RN-N01, RN-N10) |
| `CardChanged` / `TodoItemChanged` | Módulos Board/Todo | Quadros e listas (RN-K09) |
| `QueueStatusChanged` | `RunWorkerJob` | Rodapé "Fila: 1 rodando" |

- O contrato fica em `Application/Interfaces/Realtime/IRealtimeNotifier`; a implementação com `IHubContext` fica na Presentation (Dependency Inversion).
- O hub é **só de saída**: ações do usuário sempre passam pela API REST.
- Autenticação do hub com o mesmo token local (query `access_token`, aceito apenas em `/hubs`).
