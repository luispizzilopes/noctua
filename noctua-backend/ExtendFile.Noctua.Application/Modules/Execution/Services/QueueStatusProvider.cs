using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

public class QueueStatusProvider
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRunQueue _queue;

    public QueueStatusProvider(IUnitOfWork unitOfWork, IRunQueue queue)
    {
        _unitOfWork = unitOfWork;
        _queue = queue;
    }

    public async Task<QueueStatusResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var runs = _unitOfWork.RunRepository;

        return new QueueStatusResponse(
            await runs.CountByStateAsync(RunState.Running, cancellationToken),
            await runs.CountByStateAsync(RunState.Queued, cancellationToken),
            await runs.CountByStateAsync(RunState.Waiting, cancellationToken),
            settings.Limits.MaxConcurrentRuns,
            _queue.PausedUntilUtc);
    }
}
