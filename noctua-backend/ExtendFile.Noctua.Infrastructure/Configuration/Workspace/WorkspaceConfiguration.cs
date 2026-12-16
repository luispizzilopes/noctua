using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkspaceAggregate = ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates.Workspace;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Workspace;

public class WorkspaceConfiguration : IEntityTypeConfiguration<WorkspaceAggregate>
{
    public void Configure(EntityTypeBuilder<WorkspaceAggregate> builder)
    {
        builder.ToTable("Workspaces");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();

        // NOCASE: o nome e o caminho são únicos sem distinção de maiúsculas (macOS e Windows
        // tratam "Kerdos" e "kerdos" como a mesma pasta).
        builder.Property(x => x.Name).IsRequired().HasMaxLength(WorkspaceAggregate.NameMaxLength).UseCollation("NOCASE");
        builder.Property(x => x.Path).IsRequired().HasMaxLength(WorkspaceAggregate.PathMaxLength).UseCollation("NOCASE");
        builder.Property(x => x.Description).HasMaxLength(WorkspaceAggregate.DescriptionMaxLength);
        builder.Property(x => x.Kind).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.BaseBranch).HasMaxLength(WorkspaceAggregate.BranchMaxLength);
        builder.Property(x => x.LocalChangesPolicy).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasIndex(x => x.Path).IsUnique();
    }
}
