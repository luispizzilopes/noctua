using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetRun;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRun;

public class GetRunQueryHandler : IRequestHandler<GetRunQuery, ErrorOr<RunResponse>>
{
    private readonly GetRunUseCase _useCase;

    public GetRunQueryHandler(GetRunUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(GetRunQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Id, cancellationToken);
}
