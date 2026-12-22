using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Automation;

public class AutomationConfiguration : IEntityTypeConfiguration<AutomationAggregate>
{
    public void Configure(EntityTypeBuilder<AutomationAggregate> builder)
    {
        builder.ToTable("Automations");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.Destination);
        builder.Ignore(x => x.IsDeleted);
        builder.Ignore(x => x.HasUnrestrictedStep);

        builder.Property(x => x.Id).ValueGeneratedNever();
        // NOCASE: nome único sem distinção de maiúsculas, só entre as automações não excluídas.
        builder.Property(x => x.Name).IsRequired().HasMaxLength(Defaults.NameMaxLength).UseCollation("NOCASE");
        builder.Property(x => x.Description).HasMaxLength(Defaults.DescriptionMaxLength);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Variables).IsRequired().HasJsonConversion();
        builder.Property(x => x.ModelProfileId);
        builder.Property(x => x.DestinationKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.DestinationId);
        builder.Property(x => x.FolderId);
        builder.Property(x => x.TaskCreationMode).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.MissedRunPolicy).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.OverlapPolicy).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Priority).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ApprovalDeadlineHours);
        builder.Property(x => x.MaxRunsPerDay);
        builder.Property(x => x.MaxCostPerMonth);
        builder.Property(x => x.CreateTaskWhenNoAction).IsRequired();
        builder.Property(x => x.NotificationPreferences).IsRequired().HasJsonConversion();
        builder.Property(x => x.NotificationsMutedUntilUtc);
        builder.Property(x => x.NotificationsMutedIndefinitely).IsRequired();
        builder.Property(x => x.BudgetNotifiedDay).HasMaxLength(8);
        builder.Property(x => x.BudgetNotifiedMonth).HasMaxLength(6);
        builder.Property(x => x.ItemSourceStepKey).HasMaxLength(100);
        builder.Property(x => x.ItemSourceField).HasMaxLength(100);
        builder.Property(x => x.CurrentVersion).IsRequired();
        builder.Property(x => x.EverActivated).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.UpdatedAtUtc).IsRequired();
        builder.Property(x => x.DeletedAtUtc);

        builder.HasIndex(x => x.Name).IsUnique().HasFilter("\"DeletedAtUtc\" IS NULL");
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.FolderId);
        builder.HasOne<ExtendFile.Noctua.Domain.Modules.Organization.Aggregates.Folder>().WithMany().HasForeignKey(x => x.FolderId).OnDelete(DeleteBehavior.SetNull);

        builder.OwnsMany(x => x.Steps, step =>
        {
            step.ToTable("Steps");
            step.WithOwner().HasForeignKey("AutomationId");
            step.HasKey(s => s.Id);
            step.Ignore(s => s.DestinationOverride);
            step.Property(s => s.Id).ValueGeneratedNever();
            step.Property(s => s.Position).IsRequired();
            step.Property(s => s.Key).IsRequired().HasMaxLength(Defaults.StepKeyMaxLength);
            step.Property(s => s.Name).IsRequired().HasMaxLength(Defaults.StepNameMaxLength);
            step.Property(s => s.Instruction).IsRequired();
            step.Property(s => s.ActionType).IsRequired().HasConversion<string>().HasMaxLength(20);
            step.Property(s => s.ModelProfileId);
            step.Property(s => s.WorkspaceId);
            step.Property(s => s.Permissions).IsRequired().HasJsonConversion();
            step.Property(s => s.MaxDurationMinutes).IsRequired();
            step.Property(s => s.MaxRetries);
            step.Property(s => s.ReturnFields).IsRequired().HasJsonConversion();
            step.Property(s => s.ContextFiles).IsRequired().HasJsonConversion();
            step.Property(s => s.DestinationKind).HasConversion<string>().HasMaxLength(20);
            step.Property(s => s.DestinationId);
            step.Property(s => s.Optional).IsRequired();
            step.Property(s => s.Repeat).HasJsonConversion();
            step.Property(s => s.Unrestricted).IsRequired();
            step.Property(s => s.Email).HasJsonConversion();
            step.Property(s => s.Http).HasJsonConversion();
            step.Property(s => s.Polling).HasJsonConversion();
            step.Property(s => s.Callback).HasJsonConversion();
            step.HasIndex(s => s.WorkspaceId);
            step.HasIndex(s => s.ModelProfileId);
            step.HasIndex(s => s.DestinationId);
        });

        builder.OwnsMany(x => x.Links, link =>
        {
            link.ToTable("StepLinks");
            link.WithOwner().HasForeignKey("AutomationId");
            link.HasKey(l => l.Id);
            link.Property(l => l.Id).ValueGeneratedNever();
            link.Property(l => l.FromStepId).IsRequired();
            link.Property(l => l.ToStepId).IsRequired();
            link.Property(l => l.Order).IsRequired();
            link.Property(l => l.Condition).HasJsonConversion();
            link.Property(l => l.Timing).HasJsonConversion();
            link.Property(l => l.RequiresApproval).IsRequired();
            link.Property(l => l.ApprovalPolicy).IsRequired().HasJsonConversion();
            link.HasIndex(l => l.FromStepId);
        });

        builder.OwnsMany(x => x.Triggers, trigger =>
        {
            trigger.ToTable("Triggers");
            trigger.WithOwner().HasForeignKey("AutomationId");
            trigger.HasKey(t => t.Id);
            trigger.Property(t => t.Id).ValueGeneratedNever();
            trigger.Property(t => t.Position).IsRequired();
            trigger.Property(t => t.Type).IsRequired().HasConversion<string>().HasMaxLength(20);
            trigger.Property(t => t.SourceAutomationId);
            trigger.Property(t => t.Schedule).IsRequired().HasJsonConversion();
            trigger.Property(t => t.StartsAtUtc);
            trigger.Property(t => t.EndsAtUtc);
            trigger.Property(t => t.MaxRuns);
            trigger.Property(t => t.TimeZoneId).HasMaxLength(100);
            trigger.Property(t => t.AnchorUtc);
            trigger.Property(t => t.LastEvaluatedAtUtc);
            trigger.Property(t => t.LastFiredAtUtc);
            trigger.Property(t => t.FireCount).IsRequired();
            trigger.Property(t => t.ConsecutiveMisses).IsRequired();
            trigger.Property(t => t.Disabled).IsRequired();
            trigger.HasIndex(t => t.SourceAutomationId);
        });

        builder.OwnsMany(x => x.Tags, tag =>
        {
            tag.ToTable("AutomationTags");
            tag.WithOwner().HasForeignKey("AutomationId");
            tag.HasKey(t => t.Id);
            tag.Property(t => t.Id).ValueGeneratedNever();
            tag.Property(t => t.TagId).IsRequired();
            tag.Ignore(t => t.Value);
            tag.HasOne(t => t.Tag).WithMany().HasForeignKey(t => t.TagId).OnDelete(DeleteBehavior.Cascade);
            tag.Navigation(t => t.Tag).AutoInclude();
            tag.HasIndex("AutomationId", nameof(AutomationTag.TagId)).IsUnique();
            tag.HasIndex(t => t.TagId);
        });

        builder.OwnsMany(x => x.EntryColumns, entry =>
        {
            entry.ToTable("AutomationEntryColumns");
            entry.WithOwner().HasForeignKey("AutomationId");
            entry.HasKey(e => e.Id);
            entry.Property(e => e.Id).ValueGeneratedNever();
            entry.Property(e => e.State).IsRequired().HasConversion<string>().HasMaxLength(30);
            entry.Property(e => e.ColumnId).IsRequired();
            entry.HasIndex(e => e.ColumnId);
        });

        builder.OwnsMany(x => x.Pendencies, pendency =>
        {
            pendency.ToTable("AutomationPendencies");
            pendency.WithOwner().HasForeignKey("AutomationId");
            pendency.HasKey(p => p.Id);
            pendency.Property(p => p.Id).ValueGeneratedNever();
            pendency.Property(p => p.Kind).IsRequired().HasConversion<string>().HasMaxLength(20);
            pendency.Property(p => p.Key).IsRequired().HasMaxLength(Defaults.NameMaxLength);
            pendency.Property(p => p.Expects).HasConversion<string>().HasMaxLength(20);
            pendency.Property(p => p.StepKeys).IsRequired().HasJsonConversion();
        });

        builder.Navigation(x => x.Steps).HasField("_steps").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Links).HasField("_links").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Triggers).HasField("_triggers").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Tags).HasField("_tags").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.EntryColumns).HasField("_entryColumns").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(x => x.Pendencies).HasField("_pendencies").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
