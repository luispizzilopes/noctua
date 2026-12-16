using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.CreateAutomation;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomation;

public class CreateAutomationCommandHandler : IRequestHandler<CreateAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly CreateAutomationUseCase _useCase;

    public CreateAutomationCommandHandler(CreateAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(CreateAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Document, cancellationToken);
}
