using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.ResumeRun;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.RerunRun;

/// <summary>
/// Reexecução de uma execução final, do início ou da etapa em que parou (RN-E08); a partir de uma etapa, vale o <see cref="ResumeRunUseCase"/>. A nova execução usa a mesma versão da
/// automação, referencia a original e, a partir da etapa, reaproveita as saídas anteriores sem rodar o Claude de novo.
/// </summary>
public class RerunRunUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly RunAdmissionService _admission;
    private readonly RunCancellationService _cancellation;
    private readonly ResumeRunUseCase _resume;

    public RerunRunUseCase(IUnitOfWork unitOfWork, RunAdmissionService admission, RunCancellationService cancellation, ResumeRunUseCase resume)
    {
        _unitOfWork = unitOfWork;
        _admission = admission;
        _cancellation = cancellation;
        _resume = resume;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid runId, RerunRequest request, CancellationToken cancellationToken = default)
    {
        var original = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (original is null)
            return RunErrors.NotFound;
        if (!original.IsFinal)
            return RunErrors.NotFinal;

        // Uma execução de teste de um Rascunho só pode ser repetida enquanto a automação ainda for Rascunho.
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(original.AutomationId, cancellationToken);
        if (automation is null || automation.Status == AutomationStatus.Archived)
            return RunErrors.AutomationUnavailable;

        var fromFailed = request?.FromFailedStep ?? false;
        if (fromFailed && original.State is not (RunState.Failed or RunState.Cancelled))
            return RunErrors.NothingToResume;

        // "A partir da etapa que falhou" é um caso particular de retomar a partir de uma etapa (RN-E08, RN-E12).
        if (fromFailed)
            return await _resume.ExecuteAsync(runId, new ResumeRequest(original.NextStepKey ?? string.Empty), cancellationToken);

        var admitted = await _admission.AdmitAsync(
            new AdmissionRequest(automation, TriggerKind.Rerun, original.IsTest, Variables: original.Variables, RerunOf: original),
            cancellationToken);
        if (admitted.IsError)
            return admitted.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        _cancellation.Signal(admitted.Value.RunsToSignal);

        return RunResponse.From(admitted.Value.Run);
    }
}
