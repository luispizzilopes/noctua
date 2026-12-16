using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.ResumeAutomation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.ResumeAutomation;

public class ResumeAutomationCommandHandler : IRequestHandler<ResumeAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly ResumeAutomationUseCase _useCase;

    public ResumeAutomationCommandHandler(ResumeAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(ResumeAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
