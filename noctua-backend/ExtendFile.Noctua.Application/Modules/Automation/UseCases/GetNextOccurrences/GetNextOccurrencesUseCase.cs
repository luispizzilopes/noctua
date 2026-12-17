using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.GetNextOccurrences;

public class GetNextOccurrencesUseCase : IUseCase
{
    public const int Count = 5;

    /// <summary>Até onde olhar para frente: com gatilhos raros (um por ano, por exemplo) ainda acha a próxima.</summary>
    private static readonly TimeSpan Horizon = TimeSpan.FromDays(366 * 2);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;

    public GetNextOccurrencesUseCase(IUnitOfWork unitOfWork, IClock clock, IInstanceTimeZoneProvider timeZones)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _timeZones = timeZones;
    }

    public async Task<ErrorOr<NextOccurrencesResponse>> ExecuteAsync(Guid automationId, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var now = _clock.UtcNow;
        var instanceZone = await _timeZones.GetAsync(cancellationToken);

        // Cada gatilho entrega só as suas 5 primeiras; juntas e ordenadas, as 5 primeiras de todos são as próximas.
        var occurrences = automation.Triggers
            .SelectMany(trigger =>
            {
                var zone = TriggerSchedule.ZoneOf(trigger, instanceZone);
                return TriggerSchedule.Between(trigger, instanceZone, now, now + Horizon).Take(Count)
                    .Select(at => new OccurrenceResponse(
                        at, new DateTimeOffset(TimeZoneInfo.ConvertTimeFromUtc(at, zone), zone.GetUtcOffset(at)), zone.Id, trigger.Id));
            })
            .GroupBy(o => o.AtUtc).Select(g => g.First())
            .OrderBy(o => o.AtUtc)
            .Take(Count)
            .ToList();

        return new NextOccurrencesResponse(automation.Id, instanceZone.Id, occurrences);
    }
}
