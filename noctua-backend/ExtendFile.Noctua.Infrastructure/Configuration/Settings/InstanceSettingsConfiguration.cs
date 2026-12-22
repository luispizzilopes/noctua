using ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;
using ExtendFile.Noctua.Infrastructure.Configuration.Automation;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Settings;

public class InstanceSettingsConfiguration : IEntityTypeConfiguration<InstanceSettings>
{
    public void Configure(EntityTypeBuilder<InstanceSettings> builder)
    {
        builder.ToTable("InstanceSettings");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.TimeZoneId).IsRequired().HasMaxLength(100);
        builder.Property(x => x.SetupCompletedAtUtc);
        builder.Property(x => x.AuthorName).HasMaxLength(SettingsRanges.AuthorNameMaxLength);
        builder.Property(x => x.OsAlertsEnabled).IsRequired();
        builder.Property(x => x.DefaultModelProfileId);
        builder.Property(x => x.HttpHostAllowlist).IsRequired().HasJsonConversion();
        builder.Property(x => x.Callback).IsRequired().HasJsonConversion();

        // Value objects viram colunas da própria tabela. Complex properties (e não owned types)
        // para que alterar um deles marque o agregado como modificado e some na versão otimista.
        builder.ComplexProperty(x => x.Limits);
        builder.ComplexProperty(x => x.Retention);
        builder.ComplexProperty(x => x.QuietHours);
        builder.ComplexProperty(x => x.DailyDigest, digest =>
        {
            digest.Property(d => d.DestinationKind).HasConversion<string>().HasMaxLength(20);
        });
    }
}
