using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.ValueObject;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

/// <summary>Limites padrão da instância; automações podem sobrescrever os aplicáveis.</summary>
public sealed class Limits : ValueObject
{
    public int MinIntervalMinutes { get; private set; }
    public int MaxConcurrentRuns { get; private set; }
    public int MaxRetries { get; private set; }
    public int FailuresToSuspend { get; private set; }
    public int MaxItemsPerRepeat { get; private set; }
    public int MaxRedoCount { get; private set; }
    public int ApprovalDeadlineHours { get; private set; }

    private Limits() { }

    public static Limits Default { get; } = new()
    {
        MinIntervalMinutes = SettingsDefaults.MinIntervalMinutes,
        MaxConcurrentRuns = SettingsDefaults.MaxConcurrentRuns,
        MaxRetries = SettingsDefaults.MaxRetries,
        FailuresToSuspend = SettingsDefaults.FailuresToSuspend,
        MaxItemsPerRepeat = SettingsDefaults.MaxItemsPerRepeat,
        MaxRedoCount = SettingsDefaults.MaxRedoCount,
        ApprovalDeadlineHours = SettingsDefaults.ApprovalDeadlineHours
    };

    public static ErrorOr<Limits> Create(
        int minIntervalMinutes,
        int maxConcurrentRuns,
        int maxRetries,
        int failuresToSuspend,
        int maxItemsPerRepeat,
        int maxRedoCount,
        int approvalDeadlineHours)
    {
        var errors = new List<Error>();

        if (minIntervalMinutes < SettingsRanges.MinIntervalMinutesMin)
            errors.Add(SettingsErrors.MinIntervalMinutes);
        if (maxConcurrentRuns is < SettingsRanges.MaxConcurrentRunsMin or > SettingsRanges.MaxConcurrentRunsMax)
            errors.Add(SettingsErrors.MaxConcurrentRuns);
        if (maxRetries is < SettingsRanges.MaxRetriesMin or > SettingsRanges.MaxRetriesMax)
            errors.Add(SettingsErrors.MaxRetries);
        if (failuresToSuspend < SettingsRanges.FailuresToSuspendMin)
            errors.Add(SettingsErrors.FailuresToSuspend);
        if (maxItemsPerRepeat is < SettingsRanges.MaxItemsPerRepeatMin or > SettingsRanges.MaxItemsPerRepeatMax)
            errors.Add(SettingsErrors.MaxItemsPerRepeat);
        if (maxRedoCount is < SettingsRanges.MaxRedoCountMin or > SettingsRanges.MaxRedoCountMax)
            errors.Add(SettingsErrors.MaxRedoCount);
        if (approvalDeadlineHours is < SettingsRanges.ApprovalDeadlineHoursMin or > SettingsRanges.ApprovalDeadlineHoursMax)
            errors.Add(SettingsErrors.ApprovalDeadlineHours);

        if (errors.Count > 0)
            return errors;

        return new Limits
        {
            MinIntervalMinutes = minIntervalMinutes,
            MaxConcurrentRuns = maxConcurrentRuns,
            MaxRetries = maxRetries,
            FailuresToSuspend = failuresToSuspend,
            MaxItemsPerRepeat = maxItemsPerRepeat,
            MaxRedoCount = maxRedoCount,
            ApprovalDeadlineHours = approvalDeadlineHours
        };
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return MinIntervalMinutes;
        yield return MaxConcurrentRuns;
        yield return MaxRetries;
        yield return FailuresToSuspend;
        yield return MaxItemsPerRepeat;
        yield return MaxRedoCount;
        yield return ApprovalDeadlineHours;
    }
}
