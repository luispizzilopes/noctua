using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Todo.Aggregates;

/// <summary>TODO list (RN-K02): só nome. Os itens são agregados próprios, ligados por <c>TodoListId</c>.</summary>
public class TodoList : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;

    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private TodoList() { }

    public static ErrorOr<TodoList> Create(string name, DateTime nowUtc)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NameMaxLength)
            return TodoErrors.NameInvalid;

        return new TodoList { Id = Guid.NewGuid(), Name = trimmed, CreatedAtUtc = nowUtc, UpdatedAtUtc = nowUtc };
    }
}
