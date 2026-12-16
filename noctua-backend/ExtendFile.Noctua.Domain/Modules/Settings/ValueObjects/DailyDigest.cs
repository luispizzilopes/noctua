using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.ValueObject;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;
using ExtendFile.Noctua.Domain.Modules.Settings.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

/// <summary>
/// Resumo diário opcional (RN-N12): horário no fuso da instância e destino opcional em que
/// o resumo também vira tarefa. A existência do destino é verificada por quem o entrega.
/// </summary>
public sealed class DailyDigest : ValueObject
{
    public bool Enabled { get; private set; }
    public TimeOnly Time { get; private set; }
    public DigestDestinationKind? DestinationKind { get; private set; }
    public Guid? DestinationId { get; private set; }

    private DailyDigest() { }

    public static DailyDigest Default { get; } = new()
    {
        Enabled = false,
        Time = SettingsDefaults.DailyDigestTime
    };

    public static ErrorOr<DailyDigest> Create(
        bool enabled,
        TimeOnly time,
        DigestDestinationKind? destinationKind,
        Guid? destinationId)
    {
        if (destinationKind.HasValue != destinationId.HasValue)
            return SettingsErrors.DigestDestinationIncomplete;

        return new DailyDigest
        {
            Enabled = enabled,
            Time = time,
            DestinationKind = destinationKind,
            DestinationId = destinationId
        };
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Enabled;
        yield return Time;
        yield return DestinationKind;
        yield return DestinationId;
    }
}
