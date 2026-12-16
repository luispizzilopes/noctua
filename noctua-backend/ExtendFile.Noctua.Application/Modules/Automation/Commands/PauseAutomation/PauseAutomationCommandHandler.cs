using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.PauseAutomation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.PauseAutomation;

public class PauseAutomationCommandHandler : IRequestHandler<PauseAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly PauseAutomationUseCase _useCase;

    public PauseAutomationCommandHandler(PauseAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(PauseAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, command.CancelRunning, cancellationToken);
}
