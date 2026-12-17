using ExtendFile.Noctua.Infrastructure.Configuration.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using BoardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Board;
using CardAggregate = ExtendFile.Noctua.Domain.Modules.Board.Aggregates.Card;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Board;

public class CardConfiguration : IEntityTypeConfiguration<CardAggregate>
{
    public void Configure(EntityTypeBuilder<CardAggregate> builder)
    {
        builder.ToTable("Cards");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.IsArchived);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.BoardId).IsRequired();
        builder.Property(x => x.ColumnId).IsRequired();
        builder.Property(x => x.Position).IsRequired();
        builder.Property(x => x.MovedByUser).IsRequired();
        builder.Property(x => x.DedupKey).HasMaxLength(2200);
        builder.Property(x => x.ArchivedAtUtc);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
        builder.ConfigureTaskContent(x => x.Content);

        // Excluir o quadro leva os cartões junto. A coluna não é chave estrangeira: ela vive dentro do quadro e a
        // remoção de coluna move os cartões na mesma transação.
        builder.HasOne<BoardAggregate>().WithMany().HasForeignKey(x => x.BoardId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.BoardId, x.ColumnId, x.Position });
        builder.HasIndex(x => x.ColumnId);
        builder.HasIndex(x => x.DedupKey);
    }
}
