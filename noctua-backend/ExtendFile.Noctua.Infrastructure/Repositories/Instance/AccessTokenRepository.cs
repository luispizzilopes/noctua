using ExtendFile.Noctua.Domain.Interfaces.Repositories.Instance;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Instance;

public class AccessTokenRepository : IAccessTokenRepository
{
    private readonly AppDbContext _context;

    public AccessTokenRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<AccessToken>> ListActiveAsync(CancellationToken cancellationToken = default)
        => await _context.Set<AccessToken>().Where(x => x.RevokedAtUtc == null).ToListAsync(cancellationToken);

    public Task<bool> ExistsActiveAsync(CancellationToken cancellationToken = default)
        => _context.Set<AccessToken>().AsNoTracking().AnyAsync(x => x.RevokedAtUtc == null, cancellationToken);

    public async Task AddAsync(AccessToken token, CancellationToken cancellationToken = default)
        => await _context.Set<AccessToken>().AddAsync(token, cancellationToken);

    public async Task<int> RemoveAllAsync(CancellationToken cancellationToken = default)
    {
        var tokens = await _context.Set<AccessToken>().ToListAsync(cancellationToken);
        _context.Set<AccessToken>().RemoveRange(tokens);
        return tokens.Count;
    }
}
