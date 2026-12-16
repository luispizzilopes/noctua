using ExtendFile.Noctua.Domain.Interfaces.Repositories.Settings;
using ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Services.Settings;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Settings;

public class InstanceSettingsRepository : IInstanceSettingsRepository
{
    private readonly AppDbContext _context;
    private readonly InstanceSettingsCache _cache;

    public InstanceSettingsRepository(AppDbContext context, InstanceSettingsCache cache)
    {
        _context = context;
        _cache = cache;
    }

    public async Task<InstanceSettings> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _context.Set<InstanceSettings>()
            .FirstOrDefaultAsync(x => x.Id == InstanceSettings.SingletonId, cancellationToken);

        if (settings is not null)
            return settings;

        // A migration já cria a linha; isto cobre um banco em que ela tenha sido apagada.
        settings = InstanceSettings.CreateDefault();
        await _context.Set<InstanceSettings>().AddAsync(settings, cancellationToken);
        return settings;
    }

    public async Task<InstanceSettingsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        if (_cache.TryGet(out var cached))
            return cached;

        var settings = await _context.Set<InstanceSettings>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == InstanceSettings.SingletonId, cancellationToken)
            ?? InstanceSettings.CreateDefault();

        var snapshot = settings.ToSnapshot();
        _cache.Set(snapshot);
        return snapshot;
    }
}
