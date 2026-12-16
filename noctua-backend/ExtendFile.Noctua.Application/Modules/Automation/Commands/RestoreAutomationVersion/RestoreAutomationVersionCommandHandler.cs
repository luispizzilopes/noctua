using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.RestoreAutomationVersion;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.RestoreAutomationVersion;

public class RestoreAutomationVersionCommandHandler : IRequestHandler<RestoreAutomationVersionCommand, ErrorOr<AutomationResponse>>
{
    private readonly RestoreAutomationVersionUseCase _useCase;

    public RestoreAutomationVersionCommandHandler(RestoreAutomationVersionUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(RestoreAutomationVersionCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, command.Number, cancellationToken);
}
