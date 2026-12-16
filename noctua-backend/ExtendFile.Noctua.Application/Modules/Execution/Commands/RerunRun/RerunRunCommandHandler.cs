using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.RerunRun;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RerunRun;

public class RerunRunCommandHandler : IRequestHandler<RerunRunCommand, ErrorOr<RunResponse>>
{
    private readonly RerunRunUseCase _useCase;

    public RerunRunCommandHandler(RerunRunUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(RerunRunCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, command.Request, cancellationToken);
}
