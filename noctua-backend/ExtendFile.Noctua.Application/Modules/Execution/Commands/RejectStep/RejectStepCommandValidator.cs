using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.RejectStep;

public class RejectStepCommandValidator : AbstractValidator<RejectStepCommand>
{
    public const int CommentMaxLength = 2000;

    public RejectStepCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Informe como rejeitar: encerrar ou refazer.");

        When(x => x.Request is not null, () =>
        {
            RuleFor(x => x.Request.Mode).IsInEnum().WithMessage("Escolha encerrar ou refazer.");
            RuleFor(x => x.Request.Comment).MaximumLength(CommentMaxLength)
                .WithMessage($"O comentário deve ter no máximo {CommentMaxLength} caracteres.");
            RuleFor(x => x.Request.Comment).NotEmpty().WithMessage(RunErrors.RedoCommentRequired.Description)
                .When(x => x.Request.Mode == RejectMode.Redo);
        });
    }
}
