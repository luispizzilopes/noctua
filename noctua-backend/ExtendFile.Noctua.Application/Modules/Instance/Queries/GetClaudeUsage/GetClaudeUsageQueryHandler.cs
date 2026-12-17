using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetClaudeUsage;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetClaudeUsage;

public class GetClaudeUsageQueryHandler : IRequestHandler<GetClaudeUsageQuery, ErrorOr<ClaudeUsageResponse>>
{
    private readonly GetClaudeUsageUseCase _useCase;

    public GetClaudeUsageQueryHandler(GetClaudeUsageUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ClaudeUsageResponse>> Handle(GetClaudeUsageQuery request, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
