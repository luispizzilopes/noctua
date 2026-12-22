using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.ResumeRun;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumeRun;

public class ResumeRunCommandHandler : IRequestHandler<ResumeRunCommand, ErrorOr<RunResponse>>
{
    private readonly ResumeRunUseCase _useCase;

    public ResumeRunCommandHandler(ResumeRunUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(ResumeRunCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, command.Request, cancellationToken);
}
