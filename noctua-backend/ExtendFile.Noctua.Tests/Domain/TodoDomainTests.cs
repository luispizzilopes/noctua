using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Todo.Constants;
using ExtendFile.Noctua.Domain.Modules.Todo.Enums;
using ExtendFile.Noctua.Domain.Modules.Todo.Events;
using ExtendFile.Noctua.Tests.Support;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Tests.Domain;

public class TodoTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;
    private static readonly DateTime Later = Now.AddHours(1);

    private static TodoItemAggregate NewItem()
    {
        var item = TodoItemAggregate.Create(Guid.NewGuid(), TaskContent.CreateManual("Atualizar README", null, null, null, null).Value, 1024, Now);
        item.ClearDomainEvents();
        return item;
    }

    [Fact]
    public void List_is_created_with_a_trimmed_name()
    {
        var list = TodoListAggregate.Create("  Pessoal ", Now).Value;

        Assert.Equal("Pessoal", list.Name);
        Assert.Equal(Now, list.CreatedAtUtc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void List_without_a_name_is_rejected(string name)
        => Assert.Contains(TodoErrors.NameInvalid, TodoListAggregate.Create(name, Now).Errors);

    [Fact]
    public void List_name_above_the_limit_is_rejected()
        => Assert.Contains(TodoErrors.NameInvalid, TodoListAggregate.Create(new string('a', TodoListAggregate.NameMaxLength + 1), Now).Errors);

    [Fact]
    public void New_item_is_pending_without_a_completion_date_and_raises_created()
    {
        var listId = Guid.NewGuid();

        var item = TodoItemAggregate.Create(listId, TaskContent.CreateManual("X", null, null, null, null).Value, 1024, Now);

        Assert.Equal(TodoItemStatus.Pending, item.Status);
        Assert.Null(item.CompletedAtUtc);
        Assert.Equal(new TodoItemChanged(item.Id, listId, TodoItemChange.Created), Assert.Single(item.DomainEvents));
    }

    [Fact]
    public void Toggle_completes_with_the_date_and_reopens_clearing_it()
    {
        var item = NewItem();

        item.Toggle(Later);
        Assert.Equal(TodoItemStatus.Completed, item.Status);
        Assert.Equal(Later, item.CompletedAtUtc);

        item.Toggle(Later.AddHours(1));
        Assert.Equal(TodoItemStatus.Pending, item.Status);
        Assert.Null(item.CompletedAtUtc);

        Assert.Equal([TodoItemChange.Completed, TodoItemChange.Reopened],
            item.DomainEvents.Cast<TodoItemChanged>().Select(e => e.Change).ToArray());
    }

    [Fact]
    public void Move_changes_the_position_and_raises_moved_while_reposition_is_silent()
    {
        var item = NewItem();

        item.Reposition(5);
        Assert.Empty(item.DomainEvents);

        item.Move(512, Later);
        Assert.Equal(512, item.Position);
        Assert.Equal(TodoItemChange.Moved, ((TodoItemChanged)Assert.Single(item.DomainEvents)).Change);
    }

    [Fact]
    public void Update_content_and_delete_raise_their_events()
    {
        var item = NewItem();

        item.UpdateContent(TaskContent.CreateManual("Novo", null, null, null, null).Value, Later);
        item.MarkDeleted();

        Assert.Equal("Novo", item.Content.Title);
        Assert.Equal([TodoItemChange.Updated, TodoItemChange.Deleted],
            item.DomainEvents.Cast<TodoItemChanged>().Select(e => e.Change).ToArray());
    }
}
