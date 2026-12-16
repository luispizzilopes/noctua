using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.WakeWaitingRuns;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns;

public class WakeWaitingRunsCommandHandler : IRequestHandler<WakeWaitingRunsCommand, ErrorOr<int>>
{
    private readonly WakeWaitingRunsUseCase _useCase;

    public WakeWaitingRunsCommandHandler(WakeWaitingRunsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<int>> Handle(WakeWaitingRunsCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
