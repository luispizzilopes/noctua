using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Infrastructure.Configuration.ModelProfile;

public class ModelProfileConfiguration : IEntityTypeConfiguration<ModelProfileAggregate>
{
    public void Configure(EntityTypeBuilder<ModelProfileAggregate> builder)
    {
        builder.ToTable("ModelProfiles");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();

        // NOCASE: o nome é único sem distinção de maiúsculas.
        builder.Property(x => x.Name).IsRequired().HasMaxLength(ModelProfileAggregate.NameMaxLength).UseCollation("NOCASE");
        builder.Property(x => x.Provider).IsRequired().HasMaxLength(ModelProviders.MaxLength);
        builder.Property(x => x.Model).IsRequired().HasMaxLength(ClaudeModelName.MaxLength);
        builder.Property(x => x.Effort).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.MaxTurns).IsRequired();
        builder.Property(x => x.FallbackModel).HasMaxLength(ClaudeModelName.MaxLength);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
    }
}
