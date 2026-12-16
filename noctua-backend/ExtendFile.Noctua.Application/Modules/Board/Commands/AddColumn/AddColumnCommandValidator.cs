using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.AddColumn;

public class AddColumnCommandValidator : AbstractValidator<AddColumnCommand>
{
    public AddColumnCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("O nome da coluna é obrigatório.")
            .MaximumLength(BoardAggregate.ColumnNameMaxLength).WithMessage($"O nome da coluna deve ter no máximo {BoardAggregate.ColumnNameMaxLength} caracteres.");
    }
}
