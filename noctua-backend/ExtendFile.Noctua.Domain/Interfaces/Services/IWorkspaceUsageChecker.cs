namespace ExtendFile.Noctua.Domain.Interfaces.Services;

public interface IWorkspaceUsageChecker
{
    /// <summary>Nomes das automações ativas que usam o espaço de trabalho (vazio = livre para excluir).</summary>
    Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid workspaceId, CancellationToken cancellationToken = default);
}
