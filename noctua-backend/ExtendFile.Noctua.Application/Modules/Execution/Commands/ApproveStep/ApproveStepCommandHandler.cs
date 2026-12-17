using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.ApproveStep;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ApproveStep;

public class ApproveStepCommandHandler : IRequestHandler<ApproveStepCommand, ErrorOr<RunResponse>>
{
    private readonly ApproveStepUseCase _useCase;

    public ApproveStepCommandHandler(ApproveStepUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(ApproveStepCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, command.Request, cancellationToken);
}
