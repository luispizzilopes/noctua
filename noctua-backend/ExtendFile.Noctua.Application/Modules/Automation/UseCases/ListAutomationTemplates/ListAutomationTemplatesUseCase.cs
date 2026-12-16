using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Services;

namespace ExtendFile.Noctua.Application.Modules.Automation.UseCases.ListAutomationTemplates;

public class ListAutomationTemplatesUseCase : IUseCase
{
    public Task<ErrorOr<IReadOnlyList<AutomationTemplateResponse>>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AutomationTemplateResponse> templates = AutomationTemplates.All
            .Select(t => new AutomationTemplateResponse(t.Key, t.Document.Name, t.Document.Description, t.Document.Steps?.Count ?? 0))
            .ToList();

        return Task.FromResult<ErrorOr<IReadOnlyList<AutomationTemplateResponse>>>(ErrorOrFactory.From(templates));
    }
}
