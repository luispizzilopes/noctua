using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Faz de conta que automações ativas usam qualquer espaço de trabalho.</summary>
public class FakeWorkspaceUsageChecker : IWorkspaceUsageChecker
{
    private readonly string[] _automations;

    public FakeWorkspaceUsageChecker(params string[] automations) => _automations = automations;

    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(_automations);
}

/// <summary>Faz de conta que automações ativas referenciam qualquer segredo.</summary>
public class FakeSecretUsageChecker : ISecretUsageChecker
{
    private readonly string[] _automations;

    public FakeSecretUsageChecker(params string[] automations) => _automations = automations;

    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(string secretName, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(_automations);
}

/// <summary>Faz de conta que o perfil de modelo é usado pelas etapas informadas (automação, etapa).</summary>
public class FakeModelProfileUsageChecker : IModelProfileUsageChecker
{
    private readonly ModelProfileUsage[] _usages;

    public FakeModelProfileUsageChecker(params ModelProfileUsage[] usages) => _usages = usages;

    public Task<IReadOnlyList<ModelProfileUsage>> GetUsagesAsync(Guid profileId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ModelProfileUsage>>(_usages);
}

/// <summary>Faz de conta que automações ativas apontam para qualquer quadro ou lista.</summary>
public class FakeDestinationUsageChecker : IDestinationUsageChecker
{
    private readonly string[] _automations;

    public FakeDestinationUsageChecker(params string[] automations) => _automations = automations;

    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid destinationId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(_automations);
}

/// <summary>Faz de conta que automações ativas usam qualquer coluna como entrada.</summary>
public class FakeColumnUsageChecker : IColumnUsageChecker
{
    private readonly string[] _automations;

    public FakeColumnUsageChecker(params string[] automations) => _automations = automations;

    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid boardId, Guid columnId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>(_automations);
}
