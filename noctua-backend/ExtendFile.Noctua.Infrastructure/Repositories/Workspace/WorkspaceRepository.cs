using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Workspace;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Workspace;

public class WorkspaceRepository : IWorkspaceRepository
{
    private readonly AppDbContext _context;

    public WorkspaceRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<WorkspaceAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<WorkspaceAggregate>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default)
        => _context.Set<WorkspaceAggregate>().AsNoTracking()
            .AnyAsync(x => x.Name == name && (excludeId == null || x.Id != excludeId), cancellationToken);

    public Task<bool> ExistsByPathAsync(string canonicalPath, Guid? excludeId = null, CancellationToken cancellationToken = default)
        => _context.Set<WorkspaceAggregate>().AsNoTracking()
            .AnyAsync(x => x.Path == canonicalPath && (excludeId == null || x.Id != excludeId), cancellationToken);

    public Task<WorkspaceAggregate?> GetByPathAsync(string canonicalPath, CancellationToken cancellationToken = default)
        => _context.Set<WorkspaceAggregate>().FirstOrDefaultAsync(x => x.Path == canonicalPath, cancellationToken);

    public async Task AddAsync(WorkspaceAggregate workspace, CancellationToken cancellationToken = default)
        => await _context.Set<WorkspaceAggregate>().AddAsync(workspace, cancellationToken);

    public void Remove(WorkspaceAggregate workspace) => _context.Set<WorkspaceAggregate>().Remove(workspace);

    public Task<PaginedResult<WorkspaceAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<WorkspaceAggregate>().AsNoTracking()
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);
}
