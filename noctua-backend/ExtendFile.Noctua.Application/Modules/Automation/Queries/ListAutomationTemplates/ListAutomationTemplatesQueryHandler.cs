using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.ListAutomationTemplates;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomationTemplates;

public class ListAutomationTemplatesQueryHandler : IRequestHandler<ListAutomationTemplatesQuery, ErrorOr<IReadOnlyList<AutomationTemplateResponse>>>
{
    private readonly ListAutomationTemplatesUseCase _useCase;

    public ListAutomationTemplatesQueryHandler(ListAutomationTemplatesUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<IReadOnlyList<AutomationTemplateResponse>>> Handle(ListAutomationTemplatesQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
