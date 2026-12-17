using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.ValidateAssistantPath;

public class ValidateAssistantPathCommandValidator : AbstractValidator<ValidateAssistantPathCommand>
{
    public ValidateAssistantPathCommandValidator()
    {
        RuleFor(x => x.Request.Key).NotEmpty().WithMessage("Informe a chave do caminho.").MaximumLength(80).WithMessage("A chave deve ter no máximo 80 caracteres.");
        RuleFor(x => x.Request.Path).NotEmpty().WithMessage("Informe o caminho.").MaximumLength(1024).WithMessage("O caminho deve ter no máximo 1024 caracteres.");
    }
}
