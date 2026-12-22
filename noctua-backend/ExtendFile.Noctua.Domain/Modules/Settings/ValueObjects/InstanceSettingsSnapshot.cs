namespace ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

/// <summary>
/// Cópia imutável das configurações, segura para ficar em cache e ser lida por qualquer módulo.
/// </summary>
public sealed record InstanceSettingsSnapshot(
    string TimeZoneId,
    Limits Limits,
    Retention Retention,
    QuietHours QuietHours,
    DailyDigest DailyDigest,
    Guid? DefaultModelProfileId = null,
    string? AuthorName = null,
    bool OsAlertsEnabled = false,
    IReadOnlyList<string>? HttpHostAllowlist = null)
{
    /// <summary>Hosts (e porta opcional) que as etapas HTTP podem alcançar mesmo sendo de rede interna (RN-H11).</summary>
    public IReadOnlyList<string> HttpHosts => HttpHostAllowlist ?? [];
}
