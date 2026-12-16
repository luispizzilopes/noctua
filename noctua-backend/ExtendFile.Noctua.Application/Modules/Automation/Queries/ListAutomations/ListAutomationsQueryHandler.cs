using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.ListAutomations;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomations;

public class ListAutomationsQueryHandler : IRequestHandler<ListAutomationsQuery, ErrorOr<PaginedResult<AutomationSummaryResponse>>>
{
    private readonly ListAutomationsUseCase _useCase;

    public ListAutomationsQueryHandler(ListAutomationsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<AutomationSummaryResponse>>> Handle(ListAutomationsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Filter, query.Pagination, cancellationToken);
}
