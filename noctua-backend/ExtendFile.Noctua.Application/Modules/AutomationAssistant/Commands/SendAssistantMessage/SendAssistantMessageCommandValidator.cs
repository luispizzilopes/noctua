using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.SendAssistantMessage;

public class SendAssistantMessageCommandValidator : AbstractValidator<SendAssistantMessageCommand>
{
    public SendAssistantMessageCommandValidator()
    {
        RuleFor(x => x.Request.Messages).NotNull().WithMessage("Envie a conversa.");
        RuleForEach(x => x.Request.Messages).ChildRules(m =>
        {
            m.RuleFor(x => x.Role).IsInEnum().WithMessage("O autor da mensagem é inválido.");
            m.RuleFor(x => x.Content).NotNull().WithMessage("A mensagem não pode ser nula.");
        });
    }
}
