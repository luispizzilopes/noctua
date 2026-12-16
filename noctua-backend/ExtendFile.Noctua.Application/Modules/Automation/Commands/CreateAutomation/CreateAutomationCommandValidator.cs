using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomation;

public class CreateAutomationCommandValidator : AbstractValidator<CreateAutomationCommand>
{
    public CreateAutomationCommandValidator()
    {
        RuleFor(x => x.Document)
            .NotNull().WithMessage("Envie a definição da automação.");
    }
}
