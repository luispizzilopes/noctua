using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetRunLog;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunLog;

public class GetRunLogQueryHandler : IRequestHandler<GetRunLogQuery, ErrorOr<PaginedResult<RunLogEntryResponse>>>
{
    private readonly GetRunLogUseCase _useCase;

    public GetRunLogQueryHandler(GetRunLogUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<PaginedResult<RunLogEntryResponse>>> Handle(GetRunLogQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.RunId, query.Pagination, cancellationToken);
}
