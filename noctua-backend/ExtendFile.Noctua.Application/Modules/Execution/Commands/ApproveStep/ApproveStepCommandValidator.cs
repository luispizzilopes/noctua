using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ApproveStep;

public class ApproveStepCommandValidator : AbstractValidator<ApproveStepCommand>
{
    public const int SummaryMaxLength = 280;

    public ApproveStepCommandValidator()
    {
        When(x => x.Request?.EditedOutput is not null, () =>
        {
            RuleFor(x => x.Request.EditedOutput!.Summary)
                .NotEmpty().WithMessage("Informe o resumo da saída editada.")
                .MaximumLength(SummaryMaxLength).WithMessage($"O resumo deve ter no máximo {SummaryMaxLength} caracteres.");

            RuleFor(x => x.Request.EditedOutput!.Fields)
                .Must(fields => fields is null or { ValueKind: JsonValueKind.Object })
                .WithMessage(RunErrors.InvalidEditedOutput.Description);
        });
    }
}
