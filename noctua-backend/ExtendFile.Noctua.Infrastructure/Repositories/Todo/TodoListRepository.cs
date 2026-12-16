using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Todo;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Todo;

public class TodoListRepository : ITodoListRepository
{
    private readonly AppDbContext _context;

    public TodoListRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<TodoListAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<TodoListAggregate>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<TodoListAggregate?> FindByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<TodoListAggregate>().AsNoTracking().FirstOrDefaultAsync(x => x.Name == name, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<TodoListAggregate>().AsNoTracking().AnyAsync(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<TodoListAggregate>().AsNoTracking().AnyAsync(x => x.Name == name, cancellationToken);

    public async Task AddAsync(TodoListAggregate list, CancellationToken cancellationToken = default)
        => await _context.Set<TodoListAggregate>().AddAsync(list, cancellationToken);

    public void Remove(TodoListAggregate list) => _context.Set<TodoListAggregate>().Remove(list);

    public Task<PaginedResult<TodoListAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<TodoListAggregate>().AsNoTracking()
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);
}
