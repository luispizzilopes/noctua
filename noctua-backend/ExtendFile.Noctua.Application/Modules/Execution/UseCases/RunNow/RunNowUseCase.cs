using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.RunNow;

/// <summary>"Executar agora": dispara uma automação Ativa, com valores opcionais para as variáveis só nessa execução.</summary>
public class RunNowUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly RunAdmissionService _admission;
    private readonly RunCancellationService _cancellation;

    public RunNowUseCase(IUnitOfWork unitOfWork, RunAdmissionService admission, RunCancellationService cancellation)
    {
        _unitOfWork = unitOfWork;
        _admission = admission;
        _cancellation = cancellation;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid automationId, RunAutomationRequest request, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;
        if (automation.Status != AutomationStatus.Active)
            return RunErrors.AutomationNotActive;

        var unknown = (request?.Variables?.Keys.AsEnumerable() ?? []).Where(name => automation.Variables.All(v => v.Name != name)).Select(RunErrors.UnknownVariable).ToList();
        if (unknown.Count > 0)
            return unknown;

        var admitted = await _admission.AdmitAsync(
            new AdmissionRequest(automation, TriggerKind.Manual, IsTest: false, Variables: request?.Variables), cancellationToken);
        if (admitted.IsError)
            return admitted.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        _cancellation.Signal(admitted.Value.RunsToSignal);

        return RunResponse.From(admitted.Value.Run);
    }
}
