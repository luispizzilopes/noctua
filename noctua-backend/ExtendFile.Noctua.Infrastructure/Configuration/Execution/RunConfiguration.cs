using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Infrastructure.Configuration.Automation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Execution;

public class RunConfiguration : IEntityTypeConfiguration<Run>
{
    public void Configure(EntityTypeBuilder<Run> builder)
    {
        builder.ToTable("Runs");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.DomainEvents);
        builder.Ignore(x => x.IsFinal);
        builder.Ignore(x => x.LastStepRun);

        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.AutomationId).IsRequired();
        builder.Property(x => x.AutomationName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.AutomationVersion).IsRequired();
        builder.Property(x => x.DefinitionSnapshotJson);
        builder.Property(x => x.State).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Trigger).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.IsTest).IsRequired();
        builder.Property(x => x.Priority).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Variables).IsRequired().HasJsonConversion();
        builder.Property(x => x.CreatedAtUtc).IsRequired();
        builder.Property(x => x.ScheduledAtUtc).IsRequired();
        builder.Property(x => x.StartedAtUtc);
        builder.Property(x => x.FinishedAtUtc);
        builder.Property(x => x.WasDelayed).IsRequired();
        builder.Property(x => x.Reason);
        builder.Property(x => x.RerunOfId);
        builder.Property(x => x.StartFromStepKey).HasMaxLength(100);
        builder.Property(x => x.NextStepKey).HasMaxLength(100);
        builder.Property(x => x.NextWorkspaceId);
        builder.Property(x => x.ResumeAtUtc);
        builder.Property(x => x.CancellationRequested).IsRequired();
        builder.Property(x => x.CancellationReason);
        builder.Property(x => x.PartialChanges).IsRequired().HasJsonConversion();
        builder.Property(x => x.HadOptionalFailure).IsRequired();

        // Excluir a automação sem manter o histórico leva as execuções junto.
        builder.HasOne<AutomationAggregate>().WithMany().HasForeignKey(x => x.AutomationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.AutomationId, x.State });
        builder.HasIndex(x => new { x.State, x.Priority, x.ScheduledAtUtc });
        builder.HasIndex(x => x.ResumeAtUtc);

        builder.OwnsMany(x => x.StepRuns, step =>
        {
            step.ToTable("StepRuns");
            step.WithOwner().HasForeignKey("RunId");
            step.HasKey(s => s.Id);
            step.Ignore(s => s.IsOpen);
            step.Property(s => s.Id).ValueGeneratedNever();
            step.Property(s => s.StepId).IsRequired();
            step.Property(s => s.StepKey).IsRequired().HasMaxLength(100);
            step.Property(s => s.ItemIndex);
            step.Property(s => s.Attempt).IsRequired();
            step.Property(s => s.State).IsRequired().HasConversion<string>().HasMaxLength(20);
            step.Property(s => s.StartedAtUtc).IsRequired();
            step.Property(s => s.FinishedAtUtc);
            step.Property(s => s.Output).HasJsonConversion();
            step.Property(s => s.Failure).HasJsonConversion();
            step.Property(s => s.Details).HasJsonConversion();
            step.HasIndex("RunId", nameof(ExtendFile.Noctua.Domain.Modules.Execution.Entities.StepRun.StepKey));
        });
    }
}
