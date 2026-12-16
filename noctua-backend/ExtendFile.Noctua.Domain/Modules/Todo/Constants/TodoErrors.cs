using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Todo.Constants;

public static class TodoErrors
{
    public static readonly Error NotFound = Error.NotFound("TodoList.NotFound", "Lista não encontrada.");

    public static readonly Error ItemNotFound = Error.NotFound("TodoItem.NotFound", "Item não encontrado.");

    public static readonly Error NameInUse = Error.Conflict(
        "TodoList.NameInUse", "Já existe uma lista com esse nome.");

    public static readonly Error NameInvalid = Error.Validation(
        "TodoList.Name",
        $"O nome é obrigatório e deve ter no máximo {Aggregates.TodoList.NameMaxLength} caracteres.");

    public static Error InUse(IEnumerable<string> automations) => Error.Conflict(
        "TodoList.InUse",
        $"A lista é usada pelas automações ativas: {string.Join(", ", automations)}.");
}
