using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.WakeWaitingRuns;

public class WakeWaitingRunsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public WakeWaitingRunsUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <returns>Quantas execuções voltaram à fila.</returns>
    public async Task<ErrorOr<int>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var due = await _unitOfWork.RunRepository.ListWaitingDueAsync(now, cancellationToken);

        var woken = 0;
        foreach (var run in due)
        {
            if (!run.Queue(now).IsError)
                woken++;
        }

        if (woken > 0)
            await _unitOfWork.CommitAsync(cancellationToken);

        return woken;
    }
}
