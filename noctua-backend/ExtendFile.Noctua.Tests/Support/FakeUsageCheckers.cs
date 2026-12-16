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
