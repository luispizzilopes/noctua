using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.CreateCard;

public class CreateCardCommandValidator : AbstractValidator<CreateCardCommand>
{
    public CreateCardCommandValidator()
    {
        RuleFor(x => x.Request.Title)
            .NotEmpty().WithMessage("O título é obrigatório.")
            .MaximumLength(TaskContent.TitleMaxLength).WithMessage($"O título deve ter no máximo {TaskContent.TitleMaxLength} caracteres.");

        RuleFor(x => x.Request.Summary)
            .MaximumLength(TaskContent.SummaryMaxLength).WithMessage($"O resumo deve ter no máximo {TaskContent.SummaryMaxLength} caracteres.");
    }
}
