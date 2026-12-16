using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.CreateAutomationFromTemplate;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomationFromTemplate;

public class CreateAutomationFromTemplateCommandHandler : IRequestHandler<CreateAutomationFromTemplateCommand, ErrorOr<AutomationResponse>>
{
    private readonly CreateAutomationFromTemplateUseCase _useCase;

    public CreateAutomationFromTemplateCommandHandler(CreateAutomationFromTemplateUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(CreateAutomationFromTemplateCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
