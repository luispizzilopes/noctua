using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Services;

/// <summary>As próximas execuções previstas de uma automação, juntando todos os gatilhos (RN-G02). Usada pela consulta da automação e pelo painel.</summary>
public class NextOccurrencesService
{
    /// <summary>Até onde olhar para frente: com gatilhos raros (um por ano, por exemplo) ainda acha a próxima.</summary>
    private static readonly TimeSpan Horizon = TimeSpan.FromDays(366 * 2);

    public IReadOnlyList<OccurrenceResponse> For(AutomationAggregate automation, DateTime nowUtc, TimeZoneInfo instanceZone, int count)
        => automation.Triggers
            .SelectMany(trigger =>
            {
                var zone = TriggerSchedule.ZoneOf(trigger, instanceZone);
                return TriggerSchedule.Between(trigger, instanceZone, nowUtc, nowUtc + Horizon).Take(count)
                    .Select(at => new OccurrenceResponse(
                        at, new DateTimeOffset(TimeZoneInfo.ConvertTimeFromUtc(at, zone), zone.GetUtcOffset(at)), zone.Id, trigger.Id));
            })
            .GroupBy(o => o.AtUtc).Select(g => g.First())
            .OrderBy(o => o.AtUtc)
            .Take(count)
            .ToList();
}
