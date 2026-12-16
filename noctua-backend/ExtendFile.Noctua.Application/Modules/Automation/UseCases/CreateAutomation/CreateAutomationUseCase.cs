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

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.CreateAutomation;

public class CreateAutomationUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;
    private readonly IClock _clock;

    public CreateAutomationUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(AutomationDocument document, CancellationToken cancellationToken = default)
    {
        var rules = await _contextFactory.BuildRulesAsync(document, cancellationToken);
        var created = AutomationAggregate.Create(document, rules);
        if (created.IsError)
            return created.Errors;

        if (await _unitOfWork.AutomationRepository.ExistsByNameAsync(created.Value.Name, null, cancellationToken))
            return AutomationErrors.NameInUse;

        await _unitOfWork.AutomationRepository.AddAsync(created.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        // Salva mesmo incompleta (Rascunho): a resposta diz o que falta para ativar.
        var context = await _contextFactory.BuildActivationAsync(created.Value, cancellationToken);
        return AutomationResponse.From(created.Value, created.Value.GetActivationProblems(context));
    }
}
