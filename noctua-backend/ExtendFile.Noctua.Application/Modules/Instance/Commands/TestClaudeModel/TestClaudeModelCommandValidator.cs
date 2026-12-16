using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.TestClaudeModel;

public class TestClaudeModelCommandValidator : AbstractValidator<TestClaudeModelCommand>
{
    public TestClaudeModelCommandValidator()
    {
        RuleFor(x => x.Request.Model)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("O modelo é obrigatório.")
            .Must(ClaudeModelName.IsValid)
            .WithMessage($"O modelo deve começar com letra ou número e ter até {ClaudeModelName.MaxLength} caracteres (letras, números e . _ : / [ ] -).");
    }
}
