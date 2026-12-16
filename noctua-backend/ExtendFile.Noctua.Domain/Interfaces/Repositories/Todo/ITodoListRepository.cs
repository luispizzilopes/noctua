using ExtendFile.Noctua.BuildingBlocks.Pagination;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Todo;

public interface ITodoListRepository
{
    /// <summary>Rastreado, para excluir.</summary>
    Task<TodoListAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, pelo nome (sem distinção de maiúsculas).</summary>
    Task<TodoListAggregate?> FindByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, sem rastrear.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Sem distinção de maiúsculas.</summary>
    Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default);

    Task AddAsync(TodoListAggregate list, CancellationToken cancellationToken = default);

    void Remove(TodoListAggregate list);

    /// <summary>Somente leitura, por nome.</summary>
    Task<PaginedResult<TodoListAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}
