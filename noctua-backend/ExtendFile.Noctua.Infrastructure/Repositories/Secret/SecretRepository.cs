using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Secret;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Secret;

public class SecretRepository : ISecretRepository
{
    private readonly AppDbContext _context;

    public SecretRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<SecretAggregate?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<SecretAggregate>().FirstOrDefaultAsync(x => x.Name == name, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<SecretAggregate>().AsNoTracking().AnyAsync(x => x.Name == name, cancellationToken);

    public async Task<IReadOnlyList<SecretAggregate>> GetByNamesAsync(IReadOnlyCollection<string> names, CancellationToken cancellationToken = default)
        => await _context.Set<SecretAggregate>().AsNoTracking()
            .Where(x => names.Contains(x.Name))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SecretAggregate>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _context.Set<SecretAggregate>().AsNoTracking().OrderBy(x => x.Name).ToListAsync(cancellationToken);

    public async Task AddAsync(SecretAggregate secret, CancellationToken cancellationToken = default)
        => await _context.Set<SecretAggregate>().AddAsync(secret, cancellationToken);

    public void Remove(SecretAggregate secret) => _context.Set<SecretAggregate>().Remove(secret);

    public Task<PaginedResult<SecretAggregate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<SecretAggregate>().AsNoTracking()
            .OrderBy(x => x.Name)
            .ToPaginedResultAsync(pagination, cancellationToken);
}
