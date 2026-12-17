using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.ExpireApprovals;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;

public class ExpireApprovalsCommandHandler : IRequestHandler<ExpireApprovalsCommand, ErrorOr<ExpireApprovalsResult>>
{
    private readonly ExpireApprovalsUseCase _useCase;

    public ExpireApprovalsCommandHandler(ExpireApprovalsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ExpireApprovalsResult>> Handle(ExpireApprovalsCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
