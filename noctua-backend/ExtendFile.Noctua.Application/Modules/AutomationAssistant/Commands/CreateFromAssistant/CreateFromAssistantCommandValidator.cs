using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.CreateFromAssistant;

public class CreateFromAssistantCommandValidator : AbstractValidator<CreateFromAssistantCommand>
{
    public CreateFromAssistantCommandValidator()
    {
        RuleFor(x => x.Request.FileContent).NotEmpty().WithMessage("Envie a proposta.");
        RuleFor(x => x.Request.AnalysisHash).NotEmpty().WithMessage("Informe o hash da análise.");
        RuleFor(x => x.Request.NewName).MaximumLength(100).WithMessage("O nome deve ter no máximo 100 caracteres.");
    }
}
