using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Instance;

public class AccessTokenConfiguration : IEntityTypeConfiguration<AccessToken>
{
    public void Configure(EntityTypeBuilder<AccessToken> builder)
    {
        builder.ToTable("AccessTokens");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TokenHash).IsRequired().HasMaxLength(AccessToken.HashLength);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.RevokedAtUtc);

        builder.HasIndex(x => x.TokenHash).IsUnique();
    }
}
