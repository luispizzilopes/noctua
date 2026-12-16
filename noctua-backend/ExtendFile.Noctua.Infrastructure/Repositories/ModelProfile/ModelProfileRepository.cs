using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.ModelProfile;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Infrastructure.Repositories.ModelProfile;

public class ModelProfileRepository : IModelProfileRepository
{
    private readonly AppDbContext _context;

    public ModelProfileRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<ModelProfileAggregate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<ModelProfileAggregate>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<ModelProfileAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<ModelProfileAggregate>().FirstOrDefaultAsync(x => x.Name == name, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default)
        => _context.Set<ModelProfileAggregate>().AsNoTracking()
            .AnyAsync(x => x.Name == name && (excludeId == null || x.Id != excludeId), cancellationToken);

    public async Task AddAsync(ModelProfileAggregate profile, CancellationToken cancellationToken = default)
        => await _context.Set<ModelProfileAggregate>().AddAsync(profile, cancellationToken);

    public void Remove(ModelProfileAggregate profile) => _context.Set<ModelProfileAggregate>().Remove(profile);

    public Task<PaginedResult<ModelProfileAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<ModelProfileAggregate>().AsNoTracking()
            .OrderBy(x => x.Name).ThenBy(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);
}
