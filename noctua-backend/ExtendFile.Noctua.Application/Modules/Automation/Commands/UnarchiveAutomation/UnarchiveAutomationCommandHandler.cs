using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.UnarchiveAutomation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.UnarchiveAutomation;

public class UnarchiveAutomationCommandHandler : IRequestHandler<UnarchiveAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly UnarchiveAutomationUseCase _useCase;

    public UnarchiveAutomationCommandHandler(UnarchiveAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(UnarchiveAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
