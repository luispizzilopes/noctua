using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.ResumePoll;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumePoll;

public class ResumePollCommandHandler : IRequestHandler<ResumePollCommand, ErrorOr<Success>>, IRequestHandler<ResumeDuePollsCommand, ErrorOr<int>>
{
    private readonly ResumePollUseCase _useCase;

    public ResumePollCommandHandler(ResumePollUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Success>> Handle(ResumePollCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, command.Manual, command.StepRunId, cancellationToken);

    public Task<ErrorOr<int>> Handle(ResumeDuePollsCommand command, CancellationToken cancellationToken)
        => _useCase.ResumeDueAsync(cancellationToken);
}
