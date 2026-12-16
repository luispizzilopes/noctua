namespace ExtendFile.Noctua.Domain.Modules.Settings.Constants;

/// <summary>Faixas seguras aceitas para cada limite editável.</summary>
public static class SettingsRanges
{
    public const int MinIntervalMinutesMin = 1;

    public const int MaxConcurrentRunsMin = 1;
    public const int MaxConcurrentRunsMax = 10;

    public const int MaxRetriesMin = 0;
    public const int MaxRetriesMax = 10;

    public const int FailuresToSuspendMin = 1;

    public const int MaxItemsPerRepeatMin = 1;
    public const int MaxItemsPerRepeatMax = 100;

    public const int MaxRedoCountMin = 0;
    public const int MaxRedoCountMax = 10;

    public const int ApprovalDeadlineHoursMin = 1;
    public const int ApprovalDeadlineHoursMax = 24 * 30;

    public const int RetentionDaysMin = 1;

    public const int AuthorNameMaxLength = 100;
}
