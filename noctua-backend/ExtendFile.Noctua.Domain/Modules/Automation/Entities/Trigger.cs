using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>
/// Gatilho de uma automação (RN-G01, RN-G04). <see cref="Type"/> e <see cref="SourceAutomationId"/> repetem dados da
/// <see cref="Schedule"/> em colunas próprias, para consultar gatilhos encadeados sem ler o JSON.
/// </summary>
public class Trigger
{
    public Guid Id { get; private set; }
    public int Position { get; private set; }
    public TriggerType Type { get; private set; }
    public Guid? SourceAutomationId { get; private set; }
    public Schedule Schedule { get; private set; } = new(TriggerType.Manual);
    public DateTime? StartsAtUtc { get; private set; }
    public DateTime? EndsAtUtc { get; private set; }
    public int? MaxRuns { get; private set; }
    public string? TimeZoneId { get; private set; }

    // ---- estado de disparo (RN-G04 a RN-G07)

    /// <summary>Âncora dos intervalos: o início da vigência ou, sem ela, o instante em que o gatilho passou a valer.</summary>
    public DateTime? AnchorUtc { get; private set; }

    /// <summary>Até onde o agendador já olhou: o tick seguinte só considera ocorrências depois deste instante.</summary>
    public DateTime? LastEvaluatedAtUtc { get; private set; }
    public DateTime? LastFiredAtUtc { get; private set; }
    public int FireCount { get; private set; }

    /// <summary>Ocorrências perdidas seguidas (máquina desligada); zera quando uma dispara no horário (RN-G07).</summary>
    public int ConsecutiveMisses { get; private set; }

    /// <summary>Gatilho de data única que já disparou (RN-G04).</summary>
    public bool Disabled { get; private set; }

    private Trigger() { }

    internal Trigger(Guid id, TriggerSpec spec, int position)
    {
        Id = id;
        Apply(spec, position);
    }

    internal void Apply(TriggerSpec spec, int position)
    {
        Position = position;
        Type = spec.Schedule.Type;
        SourceAutomationId = spec.Schedule.SourceAutomationId;
        Schedule = spec.Schedule;
        StartsAtUtc = spec.StartsAtUtc;
        EndsAtUtc = spec.EndsAtUtc;
        MaxRuns = spec.MaxRuns;
        TimeZoneId = spec.TimeZoneId;
    }

    internal void StartClock(DateTime nowUtc)
    {
        AnchorUtc ??= StartsAtUtc ?? nowUtc;
        LastEvaluatedAtUtc = nowUtc;
        ConsecutiveMisses = 0;
    }

    internal void Record(DateTime evaluatedUntilUtc, int fired, DateTime nowUtc)
    {
        LastEvaluatedAtUtc = evaluatedUntilUtc;
        FireCount += fired;
        if (fired > 0)
            LastFiredAtUtc = nowUtc;
    }

    internal void SetMisses(int misses) => ConsecutiveMisses = misses;
    internal void Disable() => Disabled = true;
}
