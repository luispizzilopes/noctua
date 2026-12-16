namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <param name="AutomationName">Automação que usa o perfil.</param>
/// <param name="StepName">Etapa que usa o perfil; nulo quando é o perfil da própria automação.</param>
public sealed record ModelProfileUsage(string AutomationName, string? StepName = null)
{
    public override string ToString()
        => StepName is null ? $"automação \"{AutomationName}\"" : $"etapa \"{StepName}\" da automação \"{AutomationName}\"";
}

public interface IModelProfileUsageChecker
{
    /// <summary>Onde o perfil é usado (vazio = livre para excluir).</summary>
    Task<IReadOnlyList<ModelProfileUsage>> GetUsagesAsync(Guid profileId, CancellationToken cancellationToken = default);
}
