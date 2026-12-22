using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.ExtendApproval;

public class ExtendApprovalUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ExtendApprovalUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid runId, ExtendApprovalRequest request, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;

        var extended = run.ExtendApproval(TimeSpan.FromMinutes(request.Minutes), _clock.UtcNow);
        if (extended.IsError)
            return extended.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return RunResponse.From(run);
    }
}
