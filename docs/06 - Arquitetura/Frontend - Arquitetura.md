---
tipo: arquitetura
plataforma: frontend
tags: [noctua, arquitetura, frontend]
---
# Frontend — Arquitetura

Mesma arquitetura em camadas horizontais do Kerdos.

```
Page / Component
      ↓ chama
Custom Hook (use<Feature>)
      ↓ chama
Service (<domain>Service)
      ↓ chama
api.ts (axios + token local)      realtime/hub.ts (SignalR)
      ↓                                  ↑ eventos
API REST /api/v1                  Hub /hubs/noctua
```

## Regras de dependência
- **Pages** orquestram layout e chamam hooks. Não chamam services.
- **Hooks** gerenciam estado (`{ data, loading, error, reload }` / `{ execute, loading, error }`) e chamam services. Hooks que precisam de tempo real assinam eventos via `RealtimeContext`.
- **Services** são objetos literais com métodos async, sem estado.
- **Components** são presentacionais.

## Contexts
| Context | Papel |
| --- | --- |
| `ThemeContext` | Tema claro/escuro |
| `RealtimeContext` | Conexão SignalR única; `subscribe(evento, handler)` |
| `NotificationsContext` | Contador de não lidas, lista recente, avisos na tela (RN-N01, RN-N10) |
| `InstanceContext` | Status do Claude Code, fila, fuso (rodapé da sidebar) |

## Telas
As telas seguem o [[Protótipo visual]]. O editor de fluxo usa uma biblioteca de grafo (`@xyflow/react`) e o Kanban usa `@dnd-kit`.

## Stack
React 19, TypeScript, Vite, styled-components v6, react-router-dom v7, axios, `@microsoft/signalr`, `@xyflow/react` (editor de fluxo), `@dnd-kit` (Kanban e TODO), lucide-react, oxlint, prettier, vitest e Testing Library. Estrutura de pastas e rotas: [[Frontend]].
