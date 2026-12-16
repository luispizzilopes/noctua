namespace ExtendFile.Noctua.Domain.Interfaces.Services;

public interface ISecretUsageChecker
{
    /// <summary>Nomes das automações ativas que referenciam o segredo (vazio = livre para excluir).</summary>
    Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(string secretName, CancellationToken cancellationToken = default);
}
