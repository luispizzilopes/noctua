namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Fuso horário configurado na instância (RN-G01).</summary>
public interface IInstanceTimeZoneProvider
{
    Task<TimeZoneInfo> GetAsync(CancellationToken cancellationToken = default);
}
