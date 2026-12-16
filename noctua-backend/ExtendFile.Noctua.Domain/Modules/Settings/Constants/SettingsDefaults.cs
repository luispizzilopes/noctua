namespace ExtendFile.Noctua.Domain.Modules.Settings.Constants;

/// <summary>Valores padrão da instância (tabela "Valores padrão" de Limites e concorrência).</summary>
public static class SettingsDefaults
{
    public const string TimeZoneId = "UTC";

    public const int MinIntervalMinutes = 5;          // RN-G03
    public const int MaxConcurrentRuns = 2;           // RN-L01
    public const int MaxRetries = 3;                  // RN-E06
    public const int FailuresToSuspend = 5;           // RN-E07
    public const int MaxItemsPerRepeat = 5;           // RN-S18
    public const int MaxRedoCount = 3;                // RN-S25
    public const int ApprovalDeadlineHours = 24;      // RN-S09

    public const int LogRetentionDays = 90;           // RN-E11
    public const int NotificationRetentionDays = 30;  // RN-N05

    public static readonly TimeOnly QuietHoursStart = new(23, 0);   // RN-N08
    public static readonly TimeOnly QuietHoursEnd = new(7, 0);
    public static readonly TimeOnly DailyDigestTime = new(8, 0);    // RN-N12
}
