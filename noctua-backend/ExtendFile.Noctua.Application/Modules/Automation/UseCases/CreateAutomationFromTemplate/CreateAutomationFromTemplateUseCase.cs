using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using ExtendFile.Noctua.Application.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.CreateAutomationFromTemplate;

public class CreateAutomationFromTemplateUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AutomationContextFactory _contextFactory;

    public CreateAutomationFromTemplateUseCase(IUnitOfWork unitOfWork, AutomationContextFactory contextFactory)
    {
        _unitOfWork = unitOfWork;
        _contextFactory = contextFactory;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(CreateFromTemplateRequest request, CancellationToken cancellationToken = default)
    {
        var template = AutomationTemplates.Find(request.TemplateKey);
        if (template is null)
            return AutomationErrors.TemplateNotFound;

        // Espaço de trabalho e destino ficam pendentes: aparecem em ActivationProblems.
        var document = template.Document with { Name = string.IsNullOrWhiteSpace(request.Name) ? template.Document.Name : request.Name };
        var rules = await _contextFactory.BuildRulesAsync(document, cancellationToken);
        var created = AutomationAggregate.Create(document, rules);
        if (created.IsError)
            return created.Errors;

        if (await _unitOfWork.AutomationRepository.ExistsByNameAsync(created.Value.Name, null, cancellationToken))
            return AutomationErrors.NameInUse;

        await _unitOfWork.AutomationRepository.AddAsync(created.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);

        var context = await _contextFactory.BuildActivationAsync(created.Value, cancellationToken);
        return AutomationResponse.From(created.Value, created.Value.GetActivationProblems(context));
    }
}
