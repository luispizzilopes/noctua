using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TodoListAggregate = ExtendFile.Noctua.Domain.Modules.Todo.Aggregates.TodoList;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Todo;

public class TodoListConfiguration : IEntityTypeConfiguration<TodoListAggregate>
{
    public void Configure(EntityTypeBuilder<TodoListAggregate> builder)
    {
        builder.ToTable("TodoLists");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(TodoListAggregate.NameMaxLength).UseCollation("NOCASE");
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();
    }
}
