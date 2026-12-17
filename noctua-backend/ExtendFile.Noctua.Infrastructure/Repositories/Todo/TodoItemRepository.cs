using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Todo;
using ExtendFile.Noctua.Domain.Modules.Todo.Enums;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Todo;

public class TodoItemRepository : ITodoItemRepository
{
    private readonly AppDbContext _context;

    public TodoItemRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<TodoItemAggregate?> GetByIdAsync(Guid todoListId, Guid itemId, CancellationToken cancellationToken = default)
        => _context.Set<TodoItemAggregate>().FirstOrDefaultAsync(x => x.Id == itemId && x.TodoListId == todoListId, cancellationToken);

    public Task<TodoItemAggregate?> FindByIdAsync(Guid itemId, CancellationToken cancellationToken = default)
        => _context.Set<TodoItemAggregate>().FirstOrDefaultAsync(x => x.Id == itemId, cancellationToken);

    public Task<TodoItemAggregate?> FindOpenByDedupKeyAsync(Guid automationId, string dedupKey, CancellationToken cancellationToken = default)
        => _context.Set<TodoItemAggregate>()
            .Where(x => x.DedupKey == dedupKey && x.Content.AutomationId == automationId && x.Status == ExtendFile.Noctua.Domain.Modules.Todo.Enums.TodoItemStatus.Pending)
            .OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);

    public async Task AddAsync(TodoItemAggregate item, CancellationToken cancellationToken = default)
        => await _context.Set<TodoItemAggregate>().AddAsync(item, cancellationToken);

    public void Remove(TodoItemAggregate item) => _context.Set<TodoItemAggregate>().Remove(item);

    public async Task<IReadOnlyList<TodoItemAggregate>> GetByAutomationAsync(Guid automationId, CancellationToken cancellationToken = default)
        => await _context.Set<TodoItemAggregate>()
            .Where(x => x.Content.AutomationId == automationId)
            .ToListAsync(cancellationToken);

    public Task<PaginedResult<TodoItemAggregate>> ListAsync(
        Guid todoListId, bool includeCompleted, PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<TodoItemAggregate>().AsNoTracking()
            .Where(x => x.TodoListId == todoListId && (includeCompleted || x.Status == TodoItemStatus.Pending))
            .OrderBy(x => x.Position).ThenBy(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);

    public async Task<IReadOnlyList<double>> GetPositionsAsync(Guid todoListId, Guid? excludeItemId, CancellationToken cancellationToken = default)
        => await _context.Set<TodoItemAggregate>().AsNoTracking()
            .Where(x => x.TodoListId == todoListId && (excludeItemId == null || x.Id != excludeItemId))
            .OrderBy(x => x.Position)
            .Select(x => x.Position)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TodoItemAggregate>> GetAllInListAsync(Guid todoListId, Guid? excludeItemId, CancellationToken cancellationToken = default)
        => await _context.Set<TodoItemAggregate>()
            .Where(x => x.TodoListId == todoListId && (excludeItemId == null || x.Id != excludeItemId))
            .OrderBy(x => x.Position).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
}
