using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.RunNow;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;

public class RunNowCommandHandler : IRequestHandler<RunNowCommand, ErrorOr<RunResponse>>
{
    private readonly RunNowUseCase _useCase;

    public RunNowCommandHandler(RunNowUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(RunNowCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.AutomationId, command.Request, cancellationToken);
}
