using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumeRun;

public class ResumeRunCommandValidator : AbstractValidator<ResumeRunCommand>
{
    public ResumeRunCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Informe a etapa a partir da qual retomar.");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.FromStepKey).NotEmpty().WithMessage("Informe a etapa a partir da qual retomar.")
                .MaximumLength(Defaults.StepKeyMaxLength).WithMessage("A chave da etapa é inválida.");

            RuleFor(x => x.Request.InstructionOverride).MaximumLength(Defaults.InstructionMaxLength)
                .WithMessage($"A instrução deve ter no máximo {Defaults.InstructionMaxLength} caracteres.");

            RuleForEach(x => x.Request.VariableOverrides).ChildRules(variable =>
            {
                variable.RuleFor(v => v.Key).Must(Variable.IsValidName).WithMessage("O nome da variável é inválido.");
                variable.RuleFor(v => v.Value).NotNull().WithMessage("Informe o valor da variável.")
                    .MaximumLength(Defaults.VariableValueMaxLength)
                    .WithMessage($"O valor da variável deve ter no máximo {Defaults.VariableValueMaxLength} caracteres.");
            }).When(x => x.Request.VariableOverrides is not null);
        });
    }
}
