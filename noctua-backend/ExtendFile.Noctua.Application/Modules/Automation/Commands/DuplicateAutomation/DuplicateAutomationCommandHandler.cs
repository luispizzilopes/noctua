using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.DuplicateAutomation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.DuplicateAutomation;

public class DuplicateAutomationCommandHandler : IRequestHandler<DuplicateAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly DuplicateAutomationUseCase _useCase;

    public DuplicateAutomationCommandHandler(DuplicateAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(DuplicateAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
