using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.ReorderTodoItem;

public class ReorderTodoItemCommandValidator : AbstractValidator<ReorderTodoItemCommand>
{
    public ReorderTodoItemCommandValidator()
    {
        RuleFor(x => x.Request.Index)
            .GreaterThanOrEqualTo(0).WithMessage("A posição não pode ser negativa.");
    }
}
