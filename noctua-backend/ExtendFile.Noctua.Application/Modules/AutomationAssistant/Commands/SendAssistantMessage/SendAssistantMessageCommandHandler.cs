using ErrorOr;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.SendAssistantMessage;

public class SendAssistantMessageCommandHandler : IRequestHandler<SendAssistantMessageCommand, ErrorOr<AssistantReplyResponse>>
{
    private readonly SendAssistantMessageUseCase _useCase;

    public SendAssistantMessageCommandHandler(SendAssistantMessageUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AssistantReplyResponse>> Handle(SendAssistantMessageCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Request, cancellationToken);
}
