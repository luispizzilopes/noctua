using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.RejectStep;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RejectStep;

public class RejectStepCommandHandler : IRequestHandler<RejectStepCommand, ErrorOr<RunResponse>>
{
    private readonly RejectStepUseCase _useCase;

    public RejectStepCommandHandler(RejectStepUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(RejectStepCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, command.Request, cancellationToken);
}
