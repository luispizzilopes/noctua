using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.ValueObject;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

/// <summary>Por quanto tempo logs completos (RN-E11) e notificações (RN-N05) ficam guardados.</summary>
public sealed class Retention : ValueObject
{
    public int LogDays { get; private set; }
    public int NotificationDays { get; private set; }

    private Retention() { }

    public static Retention Default { get; } = new()
    {
        LogDays = SettingsDefaults.LogRetentionDays,
        NotificationDays = SettingsDefaults.NotificationRetentionDays
    };

    public static ErrorOr<Retention> Create(int logDays, int notificationDays)
    {
        var errors = new List<Error>();

        if (logDays < SettingsRanges.RetentionDaysMin)
            errors.Add(SettingsErrors.LogRetentionDays);
        if (notificationDays < SettingsRanges.RetentionDaysMin)
            errors.Add(SettingsErrors.NotificationRetentionDays);

        if (errors.Count > 0)
            return errors;

        return new Retention { LogDays = logDays, NotificationDays = notificationDays };
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return LogDays;
        yield return NotificationDays;
    }
}
