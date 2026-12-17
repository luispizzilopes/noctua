using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.ApproveStep;

public class ApproveStepUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ApproveStepUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid runId, ApproveRequest request, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;

        StepOutput? edited = null;
        if (request?.EditedOutput is { } edit)
        {
            // Sem campos novos, a edição troca só o resumo e mantém os campos da saída original.
            var original = run.PendingApproval is { } pending ? run.StepRuns.FirstOrDefault(s => s.Id == pending.StepRunId)?.Output : null;
            edited = new StepOutput(edit.Summary.Trim(), edit.Fields?.GetRawText() ?? original?.FieldsJson ?? "{}");
        }

        var approved = run.Approve(edited, _clock.UtcNow);
        if (approved.IsError)
            return approved.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return RunResponse.From(run);
    }
}
