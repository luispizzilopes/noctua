using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.CreateBoard;

public class CreateBoardCommandValidator : AbstractValidator<CreateBoardCommand>
{
    public CreateBoardCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("O nome é obrigatório.")
            .MaximumLength(BoardAggregate.NameMaxLength).WithMessage($"O nome deve ter no máximo {BoardAggregate.NameMaxLength} caracteres.");

        RuleFor(x => x.Request.Columns)
            .Must(columns => columns is null || columns.Count <= BoardAggregate.MaxColumns)
            .WithMessage($"Um quadro pode ter no máximo {BoardAggregate.MaxColumns} colunas.");

        RuleForEach(x => x.Request.Columns)
            .NotEmpty().WithMessage("O nome da coluna é obrigatório.")
            .MaximumLength(BoardAggregate.ColumnNameMaxLength).WithMessage($"O nome da coluna deve ter no máximo {BoardAggregate.ColumnNameMaxLength} caracteres.");
    }
}
