using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.RunTest;

/// <summary>
/// Execução de teste de um Rascunho (RN-A06): vale se a automação passaria na validação de ativação exceto pela falta de
/// gatilhos. Roda normalmente, sai marcada como "teste" e a automação continua Rascunho.
/// </summary>
public class RunTestUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly RunAdmissionService _admission;

    public RunTestUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, RunAdmissionService admission)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _admission = admission;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid automationId, RunAutomationRequest request, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;
        if (automation.Status != AutomationStatus.Draft)
            return RunErrors.TestOnlyDraft;

        var unknown = (request?.Variables?.Keys.AsEnumerable() ?? []).Where(name => automation.Variables.All(v => v.Name != name)).Select(RunErrors.UnknownVariable).ToList();
        if (unknown.Count > 0)
            return unknown;

        var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
        var problems = automation.GetActivationProblems(context, requireTriggers: false);
        if (problems.Count > 0)
            return problems;

        var admitted = await _admission.AdmitAsync(
            new AdmissionRequest(automation, TriggerKind.Manual, IsTest: true, Variables: request?.Variables), cancellationToken);
        if (admitted.IsError)
            return admitted.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return RunResponse.From(admitted.Value.Run);
    }
}
