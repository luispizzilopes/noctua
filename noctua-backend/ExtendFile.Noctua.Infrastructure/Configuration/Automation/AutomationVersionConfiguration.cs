using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Automation;

public class AutomationVersionConfiguration : IEntityTypeConfiguration<AutomationVersion>
{
    public void Configure(EntityTypeBuilder<AutomationVersion> builder)
    {
        builder.ToTable("AutomationVersions");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.AutomationId).IsRequired();
        builder.Property(x => x.Number).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.SnapshotJson).IsRequired();

        // Excluir a automação (sem manter o histórico) leva as versões junto.
        builder.HasOne<AutomationAggregate>().WithMany().HasForeignKey(x => x.AutomationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.AutomationId, x.Number }).IsUnique();
    }
}
