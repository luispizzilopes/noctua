using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationAggregate = ExtendFile.Noctua.Domain.Modules.Notification.Aggregates.Notification;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Notification;

public class NotificationConfiguration : IEntityTypeConfiguration<NotificationAggregate>
{
    public void Configure(EntityTypeBuilder<NotificationAggregate> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.IsRead);
        builder.Ignore(x => x.IsResolved);
        builder.Ignore(x => x.AvailableActions);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Type).IsRequired().HasConversion<string>().HasMaxLength(40);
        builder.Property(x => x.Priority).IsRequired().HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(NotificationAggregate.TitleMaxLength);
        builder.Property(x => x.Message).IsRequired().HasMaxLength(NotificationAggregate.MessageMaxLength);
        builder.Property(x => x.AutomationId);
        builder.Property(x => x.AutomationName).HasMaxLength(200);
        builder.Property(x => x.RunId);
        builder.Property(x => x.LinkKind).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.SubjectRef).HasMaxLength(200);
        builder.Property(x => x.GroupKey).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Count).IsRequired();
        builder.Property(x => x.FirstAtUtc).IsRequired();
        builder.Property(x => x.LastAtUtc).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.Alert).IsRequired();
        builder.Property(x => x.ReadAtUtc);
        builder.Property(x => x.ResolvedAtUtc);

        // As notificações sobrevivem à automação (o histórico fica): por isso nenhuma chave estrangeira.
        builder.HasIndex(x => x.LastAtUtc);
        builder.HasIndex(x => new { x.GroupKey, x.ReadAtUtc });
        builder.HasIndex(x => x.SubjectRef);
        builder.HasIndex(x => x.AutomationId);
    }
}
