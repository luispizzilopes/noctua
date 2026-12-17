using ExtendFile.Noctua.BuildingBlocks.Pagination;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Todo;

public interface ITodoItemRepository
{
    /// <summary>Rastreado, só se o item for da lista.</summary>
    Task<TodoItemAggregate?> GetByIdAsync(Guid todoListId, Guid itemId, CancellationToken cancellationToken = default);

    /// <summary>Rastreado, só pelo id do item.</summary>
    Task<TodoItemAggregate?> FindByIdAsync(Guid itemId, CancellationToken cancellationToken = default);

    /// <summary>Rastreado: item pendente da automação com a mesma chave de deduplicação (RN-K10).</summary>
    Task<TodoItemAggregate?> FindOpenByDedupKeyAsync(Guid automationId, string dedupKey, CancellationToken cancellationToken = default);

    Task AddAsync(TodoItemAggregate item, CancellationToken cancellationToken = default);

    void Remove(TodoItemAggregate item);

    /// <summary>Rastreados: todos os itens gerados pela automação (vínculo de RN-K07), em qualquer lista.</summary>
    Task<IReadOnlyList<TodoItemAggregate>> GetByAutomationAsync(Guid automationId, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, em ordem de posição.</summary>
    Task<PaginedResult<TodoItemAggregate>> ListAsync(
        Guid todoListId, bool includeCompleted, PaginationParams pagination, CancellationToken cancellationToken = default);

    /// <summary>Posições ordenadas dos itens da lista, sem o item <paramref name="excludeItemId"/>.</summary>
    Task<IReadOnlyList<double>> GetPositionsAsync(Guid todoListId, Guid? excludeItemId, CancellationToken cancellationToken = default);

    /// <summary>Rastreados, em ordem de posição, sem o item <paramref name="excludeItemId"/>.</summary>
    Task<IReadOnlyList<TodoItemAggregate>> GetAllInListAsync(Guid todoListId, Guid? excludeItemId, CancellationToken cancellationToken = default);
}
