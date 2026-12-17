using ErrorOr;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.CreateFromAssistant;

public class CreateFromAssistantCommandHandler : IRequestHandler<CreateFromAssistantCommand, ErrorOr<AutomationResponse>>
{
    private readonly CreateFromAssistantUseCase _useCase;

    public CreateFromAssistantCommandHandler(CreateFromAssistantUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(CreateFromAssistantCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
