using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using BoardColumn = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.BoardColumn;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Board;

public class BoardConfiguration : IEntityTypeConfiguration<BoardAggregate>
{
    public void Configure(EntityTypeBuilder<BoardAggregate> builder)
    {
        builder.ToTable("Boards");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        // NOCASE: o nome do quadro é único sem distinção de maiúsculas.
        builder.Property(x => x.Name).IsRequired().HasMaxLength(BoardAggregate.NameMaxLength).UseCollation("NOCASE");
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
        builder.HasIndex(x => x.Name).IsUnique();

        builder.OwnsMany(x => x.Columns, column =>
        {
            column.ToTable("BoardColumns");
            column.WithOwner().HasForeignKey("BoardId");
            column.HasKey(c => c.Id);
            column.Property(c => c.Id).ValueGeneratedNever();
            column.Property(c => c.Name).IsRequired().HasMaxLength(BoardAggregate.ColumnNameMaxLength).UseCollation("NOCASE");
            column.Property(c => c.Position).IsRequired();
            column.HasIndex("BoardId", nameof(BoardColumn.Name)).IsUnique();
        });
        builder.Navigation(x => x.Columns).HasField("_columns").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
