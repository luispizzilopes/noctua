using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.DeleteAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.DeleteAutomation;

public class DeleteAutomationCommandHandler : IRequestHandler<DeleteAutomationCommand, ErrorOr<Deleted>>
{
    private readonly DeleteAutomationUseCase _useCase;

    public DeleteAutomationCommandHandler(DeleteAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<Deleted>> Handle(DeleteAutomationCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Id, command.Request, cancellationToken);
}
