using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest;

public class RunTestCommandValidator : AbstractValidator<RunTestCommand>
{
    public RunTestCommandValidator()
    {
        RuleForEach(x => x.Request.Variables).ChildRules(variable =>
        {
            variable.RuleFor(v => v.Key).Must(Variable.IsValidName).WithMessage("O nome da variável é inválido.");
            variable.RuleFor(v => v.Value).NotNull().WithMessage("Informe o valor da variável.")
                .MaximumLength(Defaults.VariableValueMaxLength)
                .WithMessage($"O valor da variável deve ter no máximo {Defaults.VariableValueMaxLength} caracteres.");
        }).When(x => x.Request?.Variables is not null);
    }
}
