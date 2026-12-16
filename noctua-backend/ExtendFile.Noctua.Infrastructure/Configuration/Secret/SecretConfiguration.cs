using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Secret;

public class SecretConfiguration : IEntityTypeConfiguration<SecretAggregate>
{
    public void Configure(EntityTypeBuilder<SecretAggregate> builder)
    {
        builder.ToTable("Secrets");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(SecretAggregate.NameMaxLength);
        builder.Property(x => x.Description).HasMaxLength(SecretAggregate.DescriptionMaxLength);
        // Só o valor cifrado vai para o banco (RN-P10); o texto puro nunca chega aqui.
        builder.Property(x => x.EncryptedValue).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
    }
}
