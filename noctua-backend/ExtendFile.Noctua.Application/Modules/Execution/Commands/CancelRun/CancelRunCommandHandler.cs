using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.CancelRun;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.CancelRun;

public class CancelRunCommandHandler : IRequestHandler<CancelRunCommand, ErrorOr<RunResponse>>
{
    private readonly CancelRunUseCase _useCase;

    public CancelRunCommandHandler(CancelRunUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(CancelRunCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.RunId, cancellationToken);
}
