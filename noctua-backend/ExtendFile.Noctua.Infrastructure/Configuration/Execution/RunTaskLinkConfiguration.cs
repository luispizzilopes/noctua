using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Execution;

public class RunTaskLinkConfiguration : IEntityTypeConfiguration<RunTaskLink>
{
    public void Configure(EntityTypeBuilder<RunTaskLink> builder)
    {
        builder.ToTable("RunTaskLinks");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.RunId).IsRequired();
        builder.Property(x => x.AutomationId).IsRequired();
        builder.Property(x => x.LinkKey).IsRequired().HasMaxLength(200);
        builder.Property(x => x.TaskKind).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.TaskId).IsRequired();
        builder.Property(x => x.ContainerId).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        // Idempotência: uma tarefa por chave dentro da execução. Excluir a execução leva os vínculos; a tarefa fica (RN-K07).
        builder.HasIndex(x => new { x.RunId, x.LinkKey }).IsUnique();
        builder.HasIndex(x => new { x.TaskKind, x.TaskId });
        builder.HasOne<Run>().WithMany().HasForeignKey(x => x.RunId).OnDelete(DeleteBehavior.Cascade);
    }
}
