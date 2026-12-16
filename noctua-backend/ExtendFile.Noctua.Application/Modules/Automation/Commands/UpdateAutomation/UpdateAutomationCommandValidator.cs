using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.UpdateAutomation;

public class UpdateAutomationCommandValidator : AbstractValidator<UpdateAutomationCommand>
{
    public UpdateAutomationCommandValidator()
    {
        RuleFor(x => x.Document)
            .NotNull().WithMessage("Envie a definição completa da automação.");
    }
}
