using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.UpdateAutomation;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.UpdateAutomation;

public class UpdateAutomationCommandHandler : IRequestHandler<UpdateAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly UpdateAutomationUseCase _useCase;

    public UpdateAutomationCommandHandler(UpdateAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(UpdateAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, command.Document, cancellationToken);
}
