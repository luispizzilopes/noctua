using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.MoveCard;

public class MoveCardCommandValidator : AbstractValidator<MoveCardCommand>
{
    public MoveCardCommandValidator()
    {
        RuleFor(x => x.Request.Index)
            .GreaterThanOrEqualTo(0).WithMessage("A posição não pode ser negativa.");
    }
}
