using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Organization;

public class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> builder)
    {
        builder.ToTable("Folders");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(Folder.NameMaxLength).UseCollation("NOCASE");
        builder.Property(x => x.Path).IsRequired().HasMaxLength(Folder.NameMaxLength * Folder.MaxDepth + Folder.MaxDepth).UseCollation("NOCASE");
        builder.Property(x => x.Depth).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.HasIndex(x => x.Path).IsUnique();
        builder.HasIndex(x => x.ParentId);
    }
}
