using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.ListRuns;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.ListRuns;

public class ListRunsQueryHandler : IRequestHandler<ListRunsQuery, ErrorOr<PaginedResult<RunSummaryResponse>>>
{
    private readonly ListRunsUseCase _useCase;

    public ListRunsQueryHandler(ListRunsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<RunSummaryResponse>>> Handle(ListRunsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Filter, query.Pagination, cancellationToken);
}
