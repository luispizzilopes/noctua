using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.RecoverInterruptedRuns;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RecoverInterruptedRuns;

public class RecoverInterruptedRunsCommandHandler : IRequestHandler<RecoverInterruptedRunsCommand, ErrorOr<int>>
{
    private readonly RecoverInterruptedRunsUseCase _useCase;

    public RecoverInterruptedRunsCommandHandler(RecoverInterruptedRunsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<int>> Handle(RecoverInterruptedRunsCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
