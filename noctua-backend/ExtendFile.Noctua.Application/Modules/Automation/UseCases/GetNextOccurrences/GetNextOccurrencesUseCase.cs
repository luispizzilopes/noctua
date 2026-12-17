using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.GetNextOccurrences;

public class GetNextOccurrencesUseCase : IUseCase
{
    public const int Count = 5;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;
    private readonly NextOccurrencesService _occurrences;

    public GetNextOccurrencesUseCase(IUnitOfWork unitOfWork, IClock clock, IInstanceTimeZoneProvider timeZones, NextOccurrencesService occurrences)
    {
        _occurrences = occurrences;
        _unitOfWork = unitOfWork;
        _clock = clock;
        _timeZones = timeZones;
    }

    public async Task<ErrorOr<NextOccurrencesResponse>> ExecuteAsync(Guid automationId, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var instanceZone = await _timeZones.GetAsync(cancellationToken);
        var occurrences = _occurrences.For(automation, _clock.UtcNow, instanceZone, Count);

        return new NextOccurrencesResponse(automation.Id, instanceZone.Id, occurrences);
    }
}
