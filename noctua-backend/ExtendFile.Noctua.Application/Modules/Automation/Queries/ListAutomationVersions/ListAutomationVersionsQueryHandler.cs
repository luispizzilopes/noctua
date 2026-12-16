using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.ListAutomationVersions;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomationVersions;

public class ListAutomationVersionsQueryHandler : IRequestHandler<ListAutomationVersionsQuery, ErrorOr<IReadOnlyList<AutomationVersionResponse>>>
{
    private readonly ListAutomationVersionsUseCase _useCase;

    public ListAutomationVersionsQueryHandler(ListAutomationVersionsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<IReadOnlyList<AutomationVersionResponse>>> Handle(ListAutomationVersionsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Id, cancellationToken);
}
