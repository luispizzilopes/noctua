using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.RunTest;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest;

public class RunTestCommandHandler : IRequestHandler<RunTestCommand, ErrorOr<RunResponse>>
{
    private readonly RunTestUseCase _useCase;

    public RunTestCommandHandler(RunTestUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(RunTestCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.AutomationId, command.Request, cancellationToken);
}
