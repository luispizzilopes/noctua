using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.RefreshClaudeUsage;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.RefreshClaudeUsage;

public class RefreshClaudeUsageCommandHandler : IRequestHandler<RefreshClaudeUsageCommand, ErrorOr<ClaudeUsageResponse>>
{
    private readonly RefreshClaudeUsageUseCase _useCase;

    public RefreshClaudeUsageCommandHandler(RefreshClaudeUsageUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ClaudeUsageResponse>> Handle(RefreshClaudeUsageCommand request, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
