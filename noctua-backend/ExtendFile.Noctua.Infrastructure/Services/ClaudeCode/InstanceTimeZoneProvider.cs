using ExtendFile.Noctua.Domain.Common;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>Fuso da instância (RN-G01), lido das configurações em cache. Fuso inválido cai para UTC.</summary>
public sealed class InstanceTimeZoneProvider : IInstanceTimeZoneProvider
{
    private readonly IUnitOfWork _unitOfWork;

    public InstanceTimeZoneProvider(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<TimeZoneInfo> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return TimeZoneResolver.FindOr(settings.TimeZoneId, TimeZoneInfo.Utc);
    }
}
