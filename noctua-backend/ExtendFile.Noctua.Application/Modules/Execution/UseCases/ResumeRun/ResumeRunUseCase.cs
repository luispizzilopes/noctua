using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.ResumeRun;

/// <summary>
/// Reexecução de uma execução final a partir de qualquer etapa que ela percorreu (RN-E08, RN-E12). A nova execução usa a mesma
/// versão da automação, reaproveita as saídas anteriores sem chamar o Claude e carrega os ajustes só dela (RN-E13). Toda
/// reexecução a partir de uma etapa passa por aqui, inclusive "a partir da etapa que falhou".
/// </summary>
public class ResumeRunUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly RunAdmissionService _admission;
    private readonly RunCancellationService _cancellation;
    private readonly RunDefinitionLoader _definitions;

    public ResumeRunUseCase(
        IUnitOfWork unitOfWork, RunAdmissionService admission, RunCancellationService cancellation, RunDefinitionLoader definitions)
    {
        _unitOfWork = unitOfWork;
        _admission = admission;
        _cancellation = cancellation;
        _definitions = definitions;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(Guid runId, ResumeRequest request, CancellationToken cancellationToken = default)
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

        // A definição é a da versão da original, mesmo que exista uma mais nova (RN-E08): variáveis e etapas se conferem nela.
        var definition = await _definitions.LoadAsync(original, cancellationToken);
        if (definition.IsError)
            return definition.Errors;

        var declared = (definition.Value.Variables ?? []).Select(v => v.Name).ToHashSet();
        var unknown = (request.VariableOverrides?.Keys.AsEnumerable() ?? []).Where(name => !declared.Contains(name)).Select(RunErrors.UnknownVariable).ToList();
        if (unknown.Count > 0)
            return unknown;

        var admitted = await _admission.AdmitAsync(
            new AdmissionRequest(
                automation, TriggerKind.Rerun, original.IsTest, RerunOf: original,
                Resume: new ResumeAdmission(request.FromStepKey, request.InstructionOverride, request.VariableOverrides)),
            cancellationToken);
        if (admitted.IsError)
            return admitted.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        _cancellation.Signal(admitted.Value.RunsToSignal);

        return RunResponse.From(admitted.Value.Run);
    }
}
