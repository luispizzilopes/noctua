using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomationFromTemplate;

public class CreateAutomationFromTemplateCommandValidator : AbstractValidator<CreateAutomationFromTemplateCommand>
{
    public CreateAutomationFromTemplateCommandValidator()
    {
        RuleFor(x => x.Request.TemplateKey)
            .NotEmpty().WithMessage("Informe o modelo.");
    }
}
