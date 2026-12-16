---
tipo: arquitetura
tags: [noctua, arquitetura]
---
# Visão geral da arquitetura

O Noctua roda como **um único processo local** (ASP.NET Core) que expõe API REST, hub SignalR e os arquivos estáticos do frontend em `http://127.0.0.1:15000`. Os jobs de agendamento e execução rodam no mesmo processo, como `BackgroundService` (mesmo padrão do Kerdos).

```mermaid
flowchart LR
    subgraph Navegador
      UI[Frontend React<br/>servido em /]
    end
    subgraph Processo Noctua - 127.0.0.1:15000
      API[Presentation<br/>Controllers V1 + Hub SignalR]
      APP[Application<br/>Commands / Queries / UseCases]
      DOM[Domain<br/>Agregados e regras]
      INF[Infrastructure<br/>EF Core SQLite, CLI, Git, Logs]
      JOBS[BackgroundJobs<br/>Scheduler, Worker, Expirações]
    end
    subgraph Máquina do usuário
      DB[(~/.noctua/noctua.db)]
      LOGS[[~/.noctua/logs/*.jsonl]]
      CLAUDE[claude CLI<br/>login do usuário]
      REPOS[Repositórios e pastas<br/>espaços de trabalho]
      GH[git / gh]
    end
    UI -- HTTP + token local --> API
    UI <-- SignalR --> API
    API --> APP --> DOM
    JOBS --> APP
    APP -. interfaces .-> INF
    INF --> DB
    INF --> LOGS
    INF -- spawn --> CLAUDE
    CLAUDE --> REPOS
    INF --> GH
```

## Componentes
| Componente | Papel | Nota |
| --- | --- | --- |
| Frontend | SPA React servida pelo próprio backend (build em `wwwroot`) | [[Frontend - Arquitetura]] |
| API REST | Controllers V1 finos, enviam commands/queries ao MediatR | [[Backend - Fluxo de uma Requisição]] |
| Hub SignalR | Empurra estados de execução, log ao vivo, notificações e cartões | [[Tempo Real]] |
| Application | Casos de uso, orquestração do motor de execução | [[Backend - Camadas]] |
| Domain | Agregados `Automation`, `Run`, `Board`, `TodoList`, `Notification`… | [[Backend]] |
| BackgroundJobs | Scheduler de gatilhos, worker da fila, expirações e limpeza | [[Motor de Execução]] |
| Infrastructure | SQLite, adaptador do `claude` CLI, git/gh, log store, cofre | [[Integração com Claude Code]], [[Persistência]] |

## Por que um processo só
- Instalação simples para quem roda local (um binário + um serviço do SO).
- Sem Redis/Postgres: tudo que o Kerdos fazia com serviços externos vira local (SQLite, `IMemoryCache`, `Channel<T>`). Ver [[ADR-03 SQLite local em vez de PostgreSQL e Redis]].
- Frontend e API na mesma origem → sem CORS em produção. Ver [[ADR-04 Processo único servindo API e frontend]].

## Modo desenvolvimento
- Backend: `dotnet watch` em `127.0.0.1:15000`.
- Frontend: Vite em `localhost:5173` com proxy de `/api` e `/hubs` para o backend.
