using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Board.Commands.ReorderColumns;

public class ReorderColumnsCommandValidator : AbstractValidator<ReorderColumnsCommand>
{
    public ReorderColumnsCommandValidator()
    {
        RuleFor(x => x.Request.ColumnIds)
            .NotEmpty().WithMessage("Informe as colunas na nova ordem.");
    }
}
