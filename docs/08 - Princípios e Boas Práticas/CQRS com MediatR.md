---
tipo: principio
tags: [noctua, principios, cqrs]
---
# CQRS com MediatR

Toda operação é um `IRequest<ErrorOr<T>>`. Commands alteram estado; Queries apenas leem.

```
Controller / Job → IMediator.Send → Behaviors → Handler → UseCase → IUnitOfWork
```

```csharp
public record ActivateAutomationCommand(Guid AutomationId) : IRequest<ErrorOr<Success>>;

public class ActivateAutomationCommandHandler(ActivateAutomationUseCase useCase)
    : IRequestHandler<ActivateAutomationCommand, ErrorOr<Success>>
{
    public Task<ErrorOr<Success>> Handle(ActivateAutomationCommand command, CancellationToken ct)
        => useCase.ExecuteAsync(command.AutomationId, ct);
}

public class ActivateAutomationUseCase(IUnitOfWork unitOfWork, IClock clock) : IUseCase
{
    public async Task<ErrorOr<Success>> ExecuteAsync(Guid id, CancellationToken ct)
    {
        var automation = await unitOfWork.AutomationRepository.GetByIdAsync(new AutomationId(id), ct);
        if (automation is null) return AutomationErrors.NotFound;

        var workspaces = await unitOfWork.WorkspaceRepository.GetByIdsAsync(automation.WorkspaceIds, ct);
        var result = automation.Activate(workspaces, clock.UtcNow);   // RN-A05 no agregado
        if (result.IsError) return result.Errors;

        await unitOfWork.CommitAsync(ct);                              // publica AutomationActivated
        return Result.Success;
    }
}
```

## Behaviors (ordem)
1. `ValidationBehavior` — FluentValidation
2. `LoggingBehavior` — duração e resultado de cada command (útil para os jobs)
3. `RetryOnConcurrencyBehavior` — `DbUpdateConcurrencyException` até 3 vezes

O `CachingBehavior` do Kerdos não entra no início: SQLite local já é rápido. Pode voltar com `IMemoryCache` se o painel precisar.
