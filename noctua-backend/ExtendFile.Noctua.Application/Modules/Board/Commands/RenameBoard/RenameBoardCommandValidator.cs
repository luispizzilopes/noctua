using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RenameBoard;

public class RenameBoardCommandValidator : AbstractValidator<RenameBoardCommand>
{
    public RenameBoardCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("O nome é obrigatório.")
            .MaximumLength(BoardAggregate.NameMaxLength).WithMessage($"O nome deve ter no máximo {BoardAggregate.NameMaxLength} caracteres.");
    }
}
