using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.ArchiveAutomation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.ArchiveAutomation;

public class ArchiveAutomationCommandHandler : IRequestHandler<ArchiveAutomationCommand, ErrorOr<AutomationResponse>>
{
    private readonly ArchiveAutomationUseCase _useCase;

    public ArchiveAutomationCommandHandler(ArchiveAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(ArchiveAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, cancellationToken);
}
