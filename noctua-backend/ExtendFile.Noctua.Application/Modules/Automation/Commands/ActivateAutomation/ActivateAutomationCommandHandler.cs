using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.ActivateAutomation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.ActivateAutomation;

public class ActivateAutomationCommandHandler : IRequestHandler<ActivateAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly ActivateAutomationUseCase _useCase;

    public ActivateAutomationCommandHandler(ActivateAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(ActivateAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
