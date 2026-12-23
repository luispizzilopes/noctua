using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.AutomationAssistant;

public class AssistantConversationConfiguration : IEntityTypeConfiguration<AssistantConversation>
{
    public void Configure(EntityTypeBuilder<AssistantConversation> builder)
    {
        builder.ToTable("AssistantConversations");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Title).IsRequired().HasMaxLength(AssistantConversation.TitleMaxLength);
        builder.Property(x => x.TargetAutomationId);
        builder.Property(x => x.PathsJson).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();

        // A conversa sobrevive à automação-alvo (RN-I19): nenhuma chave estrangeira para Automations.
        builder.HasIndex(x => x.UpdatedAtUtc);
        builder.HasIndex(x => x.TargetAutomationId);

        builder.HasMany(x => x.Messages).WithOne().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Messages).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class AssistantMessageConfiguration : IEntityTypeConfiguration<AssistantMessage>
{
    public void Configure(EntityTypeBuilder<AssistantMessage> builder)
    {
        builder.ToTable("AssistantMessages");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Sequence).IsRequired();
        builder.Property(x => x.Role).IsRequired().HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Content).IsRequired();
        builder.Property(x => x.ReplyJson);
        builder.Property(x => x.ProposalState).IsRequired().HasConversion<string>().HasMaxLength(12);
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.ApplyingAtUtc);
        builder.Property(x => x.AppliedAtUtc);
        builder.Property(x => x.AppliedAutomationId);

        builder.HasIndex(x => new { x.ConversationId, x.Sequence }).IsUnique();
    }
}
