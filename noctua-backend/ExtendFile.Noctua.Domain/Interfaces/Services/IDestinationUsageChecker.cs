namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Quadros e TODO lists são destinos de automações (RN-K03); não se exclui um destino em uso (RN-K04).</summary>
public interface IDestinationUsageChecker
{
    /// <summary>Nomes das automações ativas que apontam para o quadro ou a lista (vazio = livre para excluir).</summary>
    Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid destinationId, CancellationToken cancellationToken = default);
}
