using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.CancelRun;

public class CancelRunUseCase : IUseCase
{
    public const string UserReason = "cancelada pelo usuário";

    private readonly IUnitOfWork _unitOfWork;
    private readonly RunCancellationService _cancellation;

    public CancelRunUseCase(IUnitOfWork unitOfWork, RunCancellationService cancellation)
    {
        _unitOfWork = unitOfWork;
        _cancellation = cancellation;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;

        var cancelled = _cancellation.Cancel(run, UserReason);
        if (cancelled.IsError)
            return cancelled.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        if (cancelled.Value)
            _cancellation.Signal([run.Id]);

        return RunResponse.From(run);
    }
}
