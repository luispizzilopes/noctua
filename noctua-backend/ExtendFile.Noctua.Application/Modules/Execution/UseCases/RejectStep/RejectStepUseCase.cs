using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.RejectStep;

public class RejectStepUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly RunDefinitionLoader _loader;

    public RejectStepUseCase(IUnitOfWork unitOfWork, IClock clock, RunDefinitionLoader loader)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _loader = loader;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid runId, RejectRequest request, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;

        var now = _clock.UtcNow;
        ErrorOr<Success> rejected;

        if (request.Mode == RejectMode.End)
        {
            rejected = run.RejectAndEnd(request.Comment, now);
        }
        else
        {
            var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
            rejected = await RedoAsync(run, request.Comment, settings.Limits.MaxRedoCount, now, cancellationToken);
        }

        if (rejected.IsError)
            return rejected.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return RunResponse.From(run);
    }

    private async Task<ErrorOr<Success>> RedoAsync(
        Domain.Modules.Execution.Aggregates.Run run, string? comment, int maxRedo, DateTime now, CancellationToken cancellationToken)
    {
        Guid? workspaceId = null;
        if (run.PendingApproval is { } approval)
        {
            // A etapa refeita disputa o espaço de trabalho como qualquer outra (RN-L02).
            var definition = await _loader.LoadAsync(run, cancellationToken);
            if (!definition.IsError && RunFlow.FindStep(definition.Value, approval.SourceStepKey) is { } step)
                workspaceId = RunFlow.WritableWorkspace(step);
        }

        return run.RejectAndRedo(comment, maxRedo, workspaceId, now);
    }
}
