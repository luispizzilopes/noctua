using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.EnqueueDueRuns;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.EnqueueDueRuns;

public class EnqueueDueRunsCommandHandler : IRequestHandler<EnqueueDueRunsCommand, ErrorOr<EnqueueDueRunsResult>>
{
    private readonly EnqueueDueRunsUseCase _useCase;

    public EnqueueDueRunsCommandHandler(EnqueueDueRunsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<EnqueueDueRunsResult>> Handle(EnqueueDueRunsCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
