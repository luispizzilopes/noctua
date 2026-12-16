---
tipo: arquitetura
plataforma: backend
tags: [noctua, arquitetura, backend, cqrs]
---
# Backend — Fluxo de uma Requisição

Idêntico ao Kerdos, trocando JWT pelo token local e Redis pelo cache em memória.

```mermaid
sequenceDiagram
    autonumber
    participant UI as Frontend
    participant MW as Middlewares (HostGuard, ErrorMiddleware, LocalToken)
    participant Ctl as Controller V1
    participant M as IMediator
    participant V as ValidationBehavior
    participant L as LoggingBehavior
    participant R as RetryOnConcurrencyBehavior
    participant H as Handler
    participant U as UseCase
    participant UoW as IUnitOfWork
    participant EV as DomainEventsPublishInterceptor
    UI->>MW: HTTP + Authorization: Bearer nct_...
    MW->>Ctl: request autenticado
    Ctl->>M: Send(Command/Query)
    M->>V: FluentValidation
    V-->>Ctl: Error.Validation (se inválido)
    V->>L: log estruturado (Serilog)
    L->>R: retry em DbUpdateConcurrencyException
    R->>H: Handle
    H->>U: ExecuteAsync(request)
    U->>UoW: repositórios + regras do domínio
    U->>UoW: CommitAsync
    UoW->>EV: SaveChanges → publica domain events
    EV-->>U: EventHandlers (tarefa, notificação, SignalR)
    U-->>Ctl: ErrorOr<T>
    Ctl-->>UI: result.ToActionResult(this)
```

## Convenções
- **Controllers finos**: enviam para o MediatR e convertem `ErrorOr` em HTTP. Não há `userId` — a instância tem um único dono.
- **Handlers finos**: delegam para um `UseCase` (`IUseCase`).
- **Escrita** sempre via `IUnitOfWork` e um único `CommitAsync` por operação.
- **Leitura** com `AsNoTracking()`.
- **Respostas** em DTOs `*Response`, nunca a entidade.
- Os jobs usam **o mesmo caminho** (`IMediator.Send`) — nenhum job tem regra própria.

Ver [[CQRS com MediatR]] e [[Tratamento de Erros]].
