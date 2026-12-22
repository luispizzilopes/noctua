using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Organization;

public class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        builder.ToTable("Tags");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(TagName.MaxLength);
        builder.Property(x => x.NormalizedName).IsRequired().HasMaxLength(TagName.MaxLength).UseCollation("NOCASE");
        builder.Property(x => x.Color).HasMaxLength(7);
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        builder.HasIndex(x => x.NormalizedName).IsUnique();
    }
}
