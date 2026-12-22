using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ExtendApproval;

public class ExtendApprovalCommandValidator : AbstractValidator<ExtendApprovalCommand>
{
    public const int MaxMinutes = 30 * 24 * 60;

    public ExtendApprovalCommandValidator()
    {
        RuleFor(x => x.Request.Minutes)
            .InclusiveBetween(1, MaxMinutes).WithMessage("Informe uma prorrogação de 1 minuto a 30 dias.")
            .WithName("minutes");
    }
}
