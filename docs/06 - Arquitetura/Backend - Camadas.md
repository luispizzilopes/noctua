---
tipo: arquitetura
plataforma: backend
tags: [noctua, arquitetura, backend]
---
# Backend — Camadas

Mesma organização do Kerdos: **Clean Architecture + DDD**, dependências sempre apontando para dentro. Prefixo dos projetos: `ExtendFile.Noctua.*`.

```mermaid
flowchart TB
    P[Presentation] --> A[Application]
    J[BackgroundJobs] --> A
    A --> D[Domain]
    I[Infrastructure] --> D
    D --> B[BuildingBlocks]
    C[CrossCutting / IoC] --> A & I & J
    P --> C
```

| Projeto | Responsabilidade | Depende de |
| --- | --- | --- |
| `ExtendFile.Noctua.BuildingBlocks` | `Entity<TId>`, `AggregateRoot<TId>`, `ValueObject`, `IDomainEvent`, paginação | — |
| `ExtendFile.Noctua.Domain` | Agregados, entidades, value objects, eventos, enums, serviços de domínio e **interfaces** de repositórios e serviços externos | BuildingBlocks |
| `ExtendFile.Noctua.Application` | Commands, Queries, Handlers finos, **UseCases**, Validators, Behaviors, EventHandlers, serviços de aplicação do motor | Domain |
| `ExtendFile.Noctua.Infrastructure` | EF Core + SQLite, repositórios, UoW, adaptador do `claude` CLI, git/gh, log store, cofre, fila | Domain |
| `ExtendFile.Noctua.BackgroundJobs` | `BackgroundService`s: scheduler, worker, expirações, limpeza | Application |
| `ExtendFile.Noctua.CrossCutting` | Registro de IoC/DI | todos |
| `ExtendFile.Noctua.Presentation` | Host ASP.NET Core, Controllers V1, Hub SignalR, auth do token local, middlewares, `wwwroot` | Application, CrossCutting |
| `ExtendFile.Noctua.Tests` | Domain, Application, Infrastructure, Integration | todos |

## Onde fica cada coisa
- **Regra de negócio** (RN-*) → método do agregado ou serviço de domínio. Ex.: `Run.Approve()`, `Automation.Activate()` (RN-A05), `FlowGraphValidator` (RN-S16).
- **Validação de entrada** → `CommandValidator` (FluentValidation).
- **Orquestração** (buscar, chamar domínio, persistir, publicar) → `UseCase`.
- **Detalhe técnico** (processo, arquivo, SQL) → Infrastructure, atrás de interface do Domain.

Ver [[Clean Architecture]], [[DDD e Módulos de Domínio]], [[Backend]].
