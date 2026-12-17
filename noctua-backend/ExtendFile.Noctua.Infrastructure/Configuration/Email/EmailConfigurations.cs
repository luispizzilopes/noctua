using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Email;

public class EmailAccountConfiguration : IEntityTypeConfiguration<EmailAccount>
{
    public void Configure(EntityTypeBuilder<EmailAccount> builder)
    {
        builder.ToTable("EmailAccounts");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.HasPassword);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(EmailAccount.NameMaxLength);
        builder.Property(x => x.Host).IsRequired().HasMaxLength(EmailAccount.HostMaxLength);
        builder.Property(x => x.Port).IsRequired();
        builder.Property(x => x.Security).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Username).HasMaxLength(254);
        // Só a senha cifrada vai para o banco (RN-P10); o texto puro nunca chega aqui.
        builder.Property(x => x.EncryptedPassword);
        builder.Property(x => x.FromAddress).IsRequired().HasMaxLength(254);
        builder.Property(x => x.FromName).HasMaxLength(EmailAccount.FromNameMaxLength);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public class EmailTemplateConfiguration : IEntityTypeConfiguration<EmailTemplate>
{
    public void Configure(EntityTypeBuilder<EmailTemplate> builder)
    {
        builder.ToTable("EmailTemplates");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(EmailTemplate.NameMaxLength);
        builder.Property(x => x.Description).HasMaxLength(EmailTemplate.DescriptionMaxLength);
        builder.Property(x => x.Subject).IsRequired().HasMaxLength(EmailTemplate.SubjectMaxLength);
        builder.Property(x => x.Body).IsRequired();
        builder.Property(x => x.Format).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique();
    }
}

public class AutomationEmailConfiguration : IEntityTypeConfiguration<AutomationEmail>
{
    public void Configure(EntityTypeBuilder<AutomationEmail> builder)
    {
        builder.ToTable("AutomationEmails");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.AutomationId).IsRequired();
        builder.Property(x => x.Enabled).IsRequired();
        builder.Property(x => x.AccountId).IsRequired();
        builder.Property(x => x.SendOn).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Subject).HasMaxLength(200);
        builder.Property(x => x.Message);
        builder.Property(x => x.LastError).HasMaxLength(500);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        builder.Property(x => x.Recipients)
            .IsRequired()
            .HasConversion(
                list => JsonSerializer.Serialize(list, (JsonSerializerOptions?)null),
                json => (IReadOnlyList<string>)(JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>()),
                new ValueComparer<IReadOnlyList<string>>(
                    (a, b) => a!.SequenceEqual(b!),
                    list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                    list => list.ToList()));

        // Um envio por automação; o modelo e a conta são apontados por id (a exclusão deles é recusada enquanto houver uso).
        builder.HasIndex(x => x.AutomationId).IsUnique();
        builder.HasIndex(x => x.AccountId);
        builder.HasIndex(x => x.TemplateId);
    }
}
