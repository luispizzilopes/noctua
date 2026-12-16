using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;
using FluentValidation;

namespace ExtendFile.Noctua.Application.Modules.Todo.Commands.CreateTodoList;

public class CreateTodoListCommandValidator : AbstractValidator<CreateTodoListCommand>
{
    public CreateTodoListCommandValidator()
    {
        RuleFor(x => x.Request.Name)
            .NotEmpty().WithMessage("O nome é obrigatório.")
            .MaximumLength(TodoListAggregate.NameMaxLength).WithMessage($"O nome deve ter no máximo {TodoListAggregate.NameMaxLength} caracteres.");
    }
}
