using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.ValueObject;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

/// <summary>
/// Horário de silêncio das notificações (RN-N08), no fuso da instância. O período pode
/// cruzar a meia-noite (ex.: 23:00–07:00). Início inclusivo, fim exclusivo.
/// </summary>
public sealed class QuietHours : ValueObject
{
    public bool Enabled { get; private set; }
    public TimeOnly Start { get; private set; }
    public TimeOnly End { get; private set; }

    private QuietHours() { }

    public static QuietHours Default { get; } = new()
    {
        Enabled = false,
        Start = SettingsDefaults.QuietHoursStart,
        End = SettingsDefaults.QuietHoursEnd
    };

    public static ErrorOr<QuietHours> Create(bool enabled, TimeOnly start, TimeOnly end)
    {
        if (enabled && start == end)
            return SettingsErrors.QuietHoursEmptyWindow;

        return new QuietHours { Enabled = enabled, Start = start, End = end };
    }

    /// <summary>Indica se o horário local informado cai dentro do período de silêncio.</summary>
    public bool Contains(TimeOnly localTime)
    {
        if (!Enabled)
            return false;

        return Start < End
            ? localTime >= Start && localTime < End
            : localTime >= Start || localTime < End;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Enabled;
        yield return Start;
        yield return End;
    }
}
