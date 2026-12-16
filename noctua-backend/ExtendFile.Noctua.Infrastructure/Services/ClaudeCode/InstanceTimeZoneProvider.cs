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
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
