using ExtendFile.Noctua.Domain.Modules.Settings.Enums;

namespace ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateSettings;

/// <summary>Documento completo de configurações: o que não for enviado não é mantido.</summary>
public record UpdateSettingsRequest(
    string TimeZoneId,
    LimitsRequest Limits,
    RetentionRequest Retention,
    QuietHoursRequest QuietHours,
    DailyDigestRequest DailyDigest);

public record LimitsRequest(
    int MinIntervalMinutes,
    int MaxConcurrentRuns,
    int MaxRetries,
    int FailuresToSuspend,
    int MaxItemsPerRepeat,
    int MaxRedoCount,
    int ApprovalDeadlineHours);

public record RetentionRequest(int LogDays, int NotificationDays);

public record QuietHoursRequest(bool Enabled, TimeOnly Start, TimeOnly End);

public record DailyDigestRequest(
    bool Enabled,
    TimeOnly Time,
    DigestDestinationKind? DestinationKind,
    Guid? DestinationId);
