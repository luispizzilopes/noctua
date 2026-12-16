using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Board;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Board;

public class BoardRepository : IBoardRepository
{
    private readonly AppDbContext _context;

    public BoardRepository(AppDbContext context)
    {
        _context = context;
    }

    // As colunas são owned: o EF as carrega junto com o quadro.
    public Task<BoardAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<BoardAggregate>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<BoardAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<BoardAggregate>().FirstOrDefaultAsync(x => x.Name == name, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default)
        => _context.Set<BoardAggregate>().AsNoTracking()
            .AnyAsync(x => x.Name == name && (excludeId == null || x.Id != excludeId), cancellationToken);

    public async Task AddAsync(BoardAggregate board, CancellationToken cancellationToken = default)
        => await _context.Set<BoardAggregate>().AddAsync(board, cancellationToken);

    public void Remove(BoardAggregate board) => _context.Set<BoardAggregate>().Remove(board);

    public Task<PaginedResult<BoardAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<BoardAggregate>().AsNoTracking()
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);
}
