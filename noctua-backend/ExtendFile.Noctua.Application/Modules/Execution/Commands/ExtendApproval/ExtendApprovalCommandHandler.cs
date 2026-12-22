using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.ExtendApproval;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ExtendApproval;

public class ExtendApprovalCommandHandler : IRequestHandler<ExtendApprovalCommand, ErrorOr<RunResponse>>
{
    private readonly ExtendApprovalUseCase _useCase;

    public ExtendApprovalCommandHandler(ExtendApprovalUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(ExtendApprovalCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, command.Request, cancellationToken);
}
