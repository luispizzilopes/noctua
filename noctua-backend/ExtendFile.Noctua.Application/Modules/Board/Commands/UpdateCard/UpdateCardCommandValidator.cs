using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.UpdateCard;

public class UpdateCardCommandValidator : AbstractValidator<UpdateCardCommand>
{
    public UpdateCardCommandValidator()
    {
        RuleFor(x => x.Request.Title)
            .NotEmpty().WithMessage("O título é obrigatório.")
            .MaximumLength(TaskContent.TitleMaxLength).WithMessage($"O título deve ter no máximo {TaskContent.TitleMaxLength} caracteres.");

        RuleFor(x => x.Request.Summary)
            .MaximumLength(TaskContent.SummaryMaxLength).WithMessage($"O resumo deve ter no máximo {TaskContent.SummaryMaxLength} caracteres.");
    }
}
