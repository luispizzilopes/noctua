using ExtendFile.Noctua.Domain.Modules.Settings.Enums;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Settings.Responses;

public record SettingsResponse(
    string TimeZoneId,
    LimitsResponse Limits,
    RetentionResponse Retention,
    QuietHoursResponse QuietHours,
    DailyDigestResponse DailyDigest,
    string? AuthorName = null,
    bool OsAlerts = false)
{
    public static SettingsResponse From(InstanceSettingsSnapshot settings) => new(
        settings.TimeZoneId,
        new LimitsResponse(
            settings.Limits.MinIntervalMinutes,
            settings.Limits.MaxConcurrentRuns,
            settings.Limits.MaxRetries,
            settings.Limits.FailuresToSuspend,
            settings.Limits.MaxItemsPerRepeat,
            settings.Limits.MaxRedoCount,
            settings.Limits.ApprovalDeadlineHours),
        new RetentionResponse(settings.Retention.LogDays, settings.Retention.NotificationDays),
        new QuietHoursResponse(settings.QuietHours.Enabled, settings.QuietHours.Start, settings.QuietHours.End),
        new DailyDigestResponse(
            settings.DailyDigest.Enabled,
            settings.DailyDigest.Time,
            settings.DailyDigest.DestinationKind,
            settings.DailyDigest.DestinationId),
        settings.AuthorName,
        settings.OsAlertsEnabled);
}

public record LimitsResponse(
    int MinIntervalMinutes,
    int MaxConcurrentRuns,
    int MaxRetries,
    int FailuresToSuspend,
    int MaxItemsPerRepeat,
    int MaxRedoCount,
    int ApprovalDeadlineHours);

public record RetentionResponse(int LogDays, int NotificationDays);

public record QuietHoursResponse(bool Enabled, TimeOnly Start, TimeOnly End);

public record DailyDigestResponse(
    bool Enabled,
    TimeOnly Time,
    DigestDestinationKind? DestinationKind,
    Guid? DestinationId);
