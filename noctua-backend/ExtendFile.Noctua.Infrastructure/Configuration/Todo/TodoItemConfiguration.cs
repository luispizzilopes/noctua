using ExtendFile.Noctua.Infrastructure.Configuration.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TodoItemAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoItem;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Todo;

public class TodoItemConfiguration : IEntityTypeConfiguration<TodoItemAggregate>
{
    public void Configure(EntityTypeBuilder<TodoItemAggregate> builder)
    {
        builder.ToTable("TodoItems");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TodoListId).IsRequired();
        builder.Property(x => x.Position).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.CompletedAtUtc);
        builder.Property(x => x.DedupKey).HasMaxLength(2200);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
        builder.ConfigureTaskContent(x => x.Content);

        builder.HasOne<TodoListAggregate>().WithMany().HasForeignKey(x => x.TodoListId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.TodoListId, x.Position });
        builder.HasIndex(x => x.DedupKey);
    }
}
