using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Usage;

/// <summary>
/// Ainda não existem automações, então nada usa nenhum espaço de trabalho.
/// Substituído pela implementação real em <c>add-automation-authoring</c>.
/// </summary>
public class NullWorkspaceUsageChecker : IWorkspaceUsageChecker
{
    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);
}

/// <summary>Idem, para segredos.</summary>
public class NullSecretUsageChecker : ISecretUsageChecker
{
    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(string secretName, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);
}

/// <summary>Idem, para perfis de modelo.</summary>
public class NullModelProfileUsageChecker : IModelProfileUsageChecker
{
    public Task<IReadOnlyList<ModelProfileUsage>> GetUsagesAsync(Guid profileId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ModelProfileUsage>>([]);
}
