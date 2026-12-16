using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.UpdateAutomation;

public class UpdateAutomationUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly IClock _clock;

    public UpdateAutomationUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(Guid id, AutomationDocument document, CancellationToken cancellationToken = default)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var before = AutomationSnapshots.Serialize(automation.ToDocument());
        var rules = await _contextFactory.BuildRulesAsync(document, cancellationToken);
        var updated = automation.Update(document, rules);
        if (updated.IsError)
            return updated.Errors;

        if (await _unitOfWork.AutomationRepository.ExistsByNameAsync(automation.Name, id, cancellationToken))
            return AutomationErrors.NameInUse;

        // Só automações que já foram ativadas guardam versões (RN-A08); salvar sem mudar nada não gera versão.
        var after = AutomationSnapshots.Serialize(automation.ToDocument());
        if (automation.EverActivated && after != before)
            await _unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion(after, _clock.UtcNow), cancellationToken);

        await _unitOfWork.CommitAsync(cancellationToken);

        var context = await _contextFactory.BuildActivationAsync(automation, cancellationToken);
        return AutomationResponse.From(automation, automation.GetActivationProblems(context));
    }
}
