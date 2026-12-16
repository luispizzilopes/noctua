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
}
