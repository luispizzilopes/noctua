using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.AdvanceRun;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.AdvanceRun;

public class AdvanceRunCommandHandler : IRequestHandler<AdvanceRunCommand, ErrorOr<Success>>
{
    private readonly AdvanceRunUseCase _useCase;

    public AdvanceRunCommandHandler(AdvanceRunUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Success>> Handle(AdvanceRunCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, cancellationToken);
}
