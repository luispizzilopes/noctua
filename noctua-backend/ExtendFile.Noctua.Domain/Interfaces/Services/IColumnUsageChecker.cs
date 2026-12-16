namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Colunas podem ser a coluna de entrada de uma automação (RN-K08); não se remove uma em uso.</summary>
public interface IColumnUsageChecker
{
    /// <summary>Nomes das automações ativas que usam a coluna como entrada (vazio = livre para remover).</summary>
    Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid boardId, Guid columnId, CancellationToken cancellationToken = default);
}
