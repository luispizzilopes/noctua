using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetRunConcurrencyLimit;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunConcurrencyLimit;

public class GetRunConcurrencyLimitQueryHandler : IRequestHandler<GetRunConcurrencyLimitQuery, ErrorOr<int>>
{
    private readonly GetRunConcurrencyLimitUseCase _useCase;

    public GetRunConcurrencyLimitQueryHandler(GetRunConcurrencyLimitUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<int>> Handle(GetRunConcurrencyLimitQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
