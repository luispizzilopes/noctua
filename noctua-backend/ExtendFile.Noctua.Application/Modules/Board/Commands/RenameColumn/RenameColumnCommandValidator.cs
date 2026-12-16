using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.RenameColumn;

public class RenameColumnCommandValidator : AbstractValidator<RenameColumnCommand>
{
    public RenameColumnCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("O nome da coluna é obrigatório.")
            .MaximumLength(BoardAggregate.ColumnNameMaxLength).WithMessage($"O nome da coluna deve ter no máximo {BoardAggregate.ColumnNameMaxLength} caracteres.");
    }
}
