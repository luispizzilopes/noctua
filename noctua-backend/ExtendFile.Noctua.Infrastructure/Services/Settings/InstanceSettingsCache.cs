using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;
using Microsoft.Extensions.Caching.Memory;

namespace ExtendFile.Noctua.Infrastructure.Services.Settings;

/// <summary>
/// Cópia em memória das configurações da instância. Invalidada explicitamente quando elas
/// mudam; a expiração curta é só uma rede de segurança contra leituras que corram com a invalidação.
/// </summary>
public class InstanceSettingsCache : IInstanceSettingsCache
{
    public const string CacheKey = "noctua:instance-settings";
    public static readonly TimeSpan SafetyExpiration = TimeSpan.FromMinutes(5);

    private readonly IMemoryCache _cache;

    public InstanceSettingsCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public bool TryGet(out InstanceSettingsSnapshot snapshot)
    {
        if (_cache.TryGetValue(CacheKey, out InstanceSettingsSnapshot? cached) && cached is not null)
        {
            snapshot = cached;
            return true;
        }

        snapshot = null!;
        return false;
    }

    public void Set(InstanceSettingsSnapshot snapshot)
        => _cache.Set(CacheKey, snapshot, SafetyExpiration);

    public void Invalidate() => _cache.Remove(CacheKey);
}
