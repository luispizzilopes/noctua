using ExtendFile.Noctua.BuildingBlocks.Pagination;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Board;

public interface ICardRepository
{
    /// <summary>Rastreado, só se o cartão for do quadro.</summary>
    Task<CardAggregate?> GetByIdAsync(Guid boardId, Guid cardId, CancellationToken cancellationToken = default);

    /// <summary>Rastreado, só pelo id do cartão (a tarefa aponta para o cartão sem saber o quadro).</summary>
    Task<CardAggregate?> FindByIdAsync(Guid cardId, CancellationToken cancellationToken = default);

    /// <summary>Rastreado: cartão não arquivado da automação com a mesma chave de deduplicação (RN-K10).</summary>
    Task<CardAggregate?> FindOpenByDedupKeyAsync(Guid automationId, string dedupKey, CancellationToken cancellationToken = default);

    Task AddAsync(CardAggregate card, CancellationToken cancellationToken = default);

    void Remove(CardAggregate card);

    /// <summary>Somente leitura. Sem <paramref name="columnId"/>, todas as colunas; ordem: coluna, posição.</summary>
    Task<PaginedResult<CardAggregate>> ListAsync(
        Guid boardId, Guid? columnId, bool includeArchived, PaginationParams pagination, CancellationToken cancellationToken = default);

    /// <summary>Rastreados: todos os cartões gerados pela automação (vínculo de RN-K07), em qualquer quadro.</summary>
    Task<IReadOnlyList<CardAggregate>> GetByAutomationAsync(Guid automationId, CancellationToken cancellationToken = default);

    /// <summary>A coluna tem cartões (arquivados contam: eles também precisam de destino)?</summary>
    Task<bool> AnyInColumnAsync(Guid columnId, CancellationToken cancellationToken = default);

    /// <summary>Posições ordenadas dos cartões não arquivados da coluna, sem o cartão <paramref name="excludeCardId"/>.</summary>
    Task<IReadOnlyList<double>> GetPositionsAsync(Guid columnId, Guid? excludeCardId, CancellationToken cancellationToken = default);

    /// <summary>Rastreados, não arquivados, em ordem de posição, sem o cartão <paramref name="excludeCardId"/>.</summary>
    Task<IReadOnlyList<CardAggregate>> GetActiveInColumnAsync(Guid columnId, Guid? excludeCardId, CancellationToken cancellationToken = default);

    /// <summary>Rastreados, todos (inclusive arquivados) da coluna, em ordem de posição.</summary>
    Task<IReadOnlyList<CardAggregate>> GetAllInColumnAsync(Guid columnId, CancellationToken cancellationToken = default);
}
