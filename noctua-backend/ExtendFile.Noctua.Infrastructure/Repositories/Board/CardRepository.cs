using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Board;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Board;

public class CardRepository : ICardRepository
{
    private readonly AppDbContext _context;

    public CardRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<CardAggregate?> GetByIdAsync(Guid boardId, Guid cardId, CancellationToken cancellationToken = default)
        => _context.Set<CardAggregate>().FirstOrDefaultAsync(x => x.Id == cardId && x.BoardId == boardId, cancellationToken);

    public Task<CardAggregate?> FindByIdAsync(Guid cardId, CancellationToken cancellationToken = default)
        => _context.Set<CardAggregate>().FirstOrDefaultAsync(x => x.Id == cardId, cancellationToken);

    public Task<CardAggregate?> FindOpenByDedupKeyAsync(Guid automationId, string dedupKey, CancellationToken cancellationToken = default)
        => _context.Set<CardAggregate>()
            .Where(x => x.DedupKey == dedupKey && x.Content.AutomationId == automationId && x.ArchivedAtUtc == null)
            .OrderBy(x => x.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);

    public async Task AddAsync(CardAggregate card, CancellationToken cancellationToken = default)
        => await _context.Set<CardAggregate>().AddAsync(card, cancellationToken);

    public void Remove(CardAggregate card) => _context.Set<CardAggregate>().Remove(card);

    public Task<PaginedResult<CardAggregate>> ListAsync(
        Guid boardId, Guid? columnId, bool includeArchived, PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<CardAggregate>().AsNoTracking()
            .Where(x => x.BoardId == boardId
                        && (columnId == null || x.ColumnId == columnId)
                        && (includeArchived || x.ArchivedAtUtc == null))
            .OrderBy(x => x.ColumnId).ThenBy(x => x.Position).ThenBy(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);

    public async Task<IReadOnlyList<CardAggregate>> GetByAutomationAsync(Guid automationId, CancellationToken cancellationToken = default)
        => await _context.Set<CardAggregate>()
            .Where(x => x.Content.AutomationId == automationId)
            .ToListAsync(cancellationToken);

    public Task<bool> AnyInColumnAsync(Guid columnId, CancellationToken cancellationToken = default)
        => _context.Set<CardAggregate>().AsNoTracking().AnyAsync(x => x.ColumnId == columnId, cancellationToken);

    public async Task<IReadOnlyList<double>> GetPositionsAsync(Guid columnId, Guid? excludeCardId, CancellationToken cancellationToken = default)
        => await _context.Set<CardAggregate>().AsNoTracking()
            .Where(x => x.ColumnId == columnId && x.ArchivedAtUtc == null && (excludeCardId == null || x.Id != excludeCardId))
            .OrderBy(x => x.Position)
            .Select(x => x.Position)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CardAggregate>> GetActiveInColumnAsync(Guid columnId, Guid? excludeCardId, CancellationToken cancellationToken = default)
        => await _context.Set<CardAggregate>()
            .Where(x => x.ColumnId == columnId && x.ArchivedAtUtc == null && (excludeCardId == null || x.Id != excludeCardId))
            .OrderBy(x => x.Position).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CardAggregate>> GetAllInColumnAsync(Guid columnId, CancellationToken cancellationToken = default)
        => await _context.Set<CardAggregate>()
            .Where(x => x.ColumnId == columnId)
            .OrderBy(x => x.Position).ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
}
