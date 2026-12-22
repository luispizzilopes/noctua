using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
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
        builder.Ignore(x => x.PendingApproval);
        builder.Ignore(x => x.CurrentItem);
        builder.Ignore(x => x.WasUnrestricted);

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
        builder.Property(x => x.OriginRunId);
        builder.Property(x => x.TriggerId);
        builder.Property(x => x.StartFromStepKey).HasMaxLength(100);
        builder.Property(x => x.ResumeOrigin).HasJsonConversion();
        builder.Property(x => x.NextStepKey).HasMaxLength(100);
        builder.Property(x => x.NextWorkspaceId);
        builder.Property(x => x.ResumeAtUtc);
        builder.Property(x => x.WaitReason).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.LastCallbackAtUtc);
        builder.Property(x => x.CancellationRequested).IsRequired();
        builder.Property(x => x.CancellationReason);
        builder.Property(x => x.PartialChanges).IsRequired().HasJsonConversion();
        builder.Property(x => x.HadOptionalFailure).IsRequired();
        builder.Property(x => x.FinalResult).HasColumnName("ResultJson").HasJsonConversion();
        builder.Property(x => x.DeliveryWarnings).IsRequired().HasJsonConversion();
        builder.Property(x => x.LogPurgedAtUtc);
        builder.Property(x => x.ActiveRepeatStepKey).HasMaxLength(100);
        builder.Property(x => x.NextItemIndex);

        // Excluir a automação sem manter o histórico leva as execuções junto.
        builder.HasOne<AutomationAggregate>().WithMany().HasForeignKey(x => x.AutomationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.AutomationId, x.State });
        builder.HasIndex(x => new { x.State, x.Priority, x.ScheduledAtUtc });
        builder.HasIndex(x => x.ResumeAtUtc);
        builder.HasIndex(x => new { x.WaitReason, x.ResumeAtUtc });   // PollDueJob: o tique de 5 s olha só as esperas de polling (RN-H23)
        builder.HasIndex(x => x.FinishedAtUtc);   // consumo, painel e retenção olham por quando a execução terminou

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
            step.Property(s => s.Revision).IsRequired();
            step.Property(s => s.State).IsRequired().HasConversion<string>().HasMaxLength(20);
            step.Property(s => s.StartedAtUtc).IsRequired();
            step.Property(s => s.FinishedAtUtc);
            step.Property(s => s.Output).HasJsonConversion();
            step.Property(s => s.Failure).HasJsonConversion();
            step.Property(s => s.Details).HasJsonConversion();
            step.Property(s => s.ReusedFromRunId);
            step.Property(s => s.Poll).HasJsonConversion();
            step.HasIndex("RunId", nameof(ExtendFile.Noctua.Domain.Modules.Execution.Entities.StepRun.StepKey));
            step.HasIndex(s => s.FinishedAtUtc);
        });

        builder.OwnsMany(x => x.Approvals, approval =>
        {
            approval.ToTable("Approvals");
            approval.WithOwner().HasForeignKey("RunId");
            approval.HasKey(a => a.Id);
            approval.Ignore(a => a.IsPending);
            approval.Property(a => a.Id).ValueGeneratedNever();
            approval.Property(a => a.StepRunId).IsRequired();
            approval.Property(a => a.SourceStepKey).IsRequired().HasMaxLength(100);
            approval.Property(a => a.ItemIndex);
            approval.Property(a => a.NextStepKey).IsRequired().HasMaxLength(100);
            approval.Property(a => a.RequestedAtUtc).IsRequired();
            approval.Property(a => a.ExpiresAtUtc).IsRequired();
            approval.Property(a => a.WarnedAtUtc);
            approval.Property(a => a.OnExpire).IsRequired().HasConversion<string>().HasMaxLength(20);
            approval.Property(a => a.MaxExtensions).IsRequired();
            approval.Property(a => a.ExtensionCount).IsRequired();
            approval.Property(a => a.DecidedAtUtc);
            approval.Property(a => a.Decision).IsRequired().HasConversion<string>().HasMaxLength(20);
            approval.Property(a => a.Comment);
            approval.Property(a => a.RedoConsumed).IsRequired();
            approval.HasIndex(a => new { a.Decision, a.ExpiresAtUtc });
        });

        builder.OwnsMany(x => x.ItemRuns, item =>
        {
            item.ToTable("ItemRuns");
            item.WithOwner().HasForeignKey("RunId");
            item.HasKey(i => i.Id);
            item.Property(i => i.Id).ValueGeneratedNever();
            item.Property(i => i.RepeatStepKey).IsRequired().HasMaxLength(100);
            item.Property(i => i.Index).IsRequired();
            item.Property(i => i.Value).IsRequired();
            item.Property(i => i.State).IsRequired().HasConversion<string>().HasMaxLength(20);
            item.Property(i => i.Summary);
            item.Property(i => i.FieldsJson);
            item.Property(i => i.FailureMessage);
        });

        builder.OwnsMany(x => x.OutputVersions, version =>
        {
            version.ToTable("StepOutputVersions");
            version.WithOwner().HasForeignKey("RunId");
            version.HasKey(v => v.Id);
            version.Property(v => v.Id).ValueGeneratedNever();
            version.Property(v => v.StepRunId).IsRequired();
            version.Property(v => v.Version).IsRequired();
            version.Property(v => v.Output).IsRequired().HasJsonConversion();
            version.Property(v => v.Edited).IsRequired();
            version.Property(v => v.CreatedAtUtc).IsRequired();
        });

        builder.OwnsMany(x => x.PollAttempts, attempt =>
        {
            attempt.ToTable("StepPollAttempts");
            attempt.WithOwner().HasForeignKey("RunId");
            attempt.HasKey(a => a.Id);
            attempt.Property(a => a.Id).ValueGeneratedNever();
            attempt.Property(a => a.StepRunId).IsRequired();
            attempt.Property(a => a.Number).IsRequired();
            attempt.Property(a => a.StartedAtUtc).IsRequired();
            attempt.Property(a => a.DurationMs).IsRequired();
            attempt.Property(a => a.HttpStatus);
            attempt.Property(a => a.Result).IsRequired().HasConversion<string>().HasMaxLength(20);
            attempt.Property(a => a.Manual).IsRequired();
            attempt.Property(a => a.ManualBy).HasMaxLength(100);
            attempt.Property(a => a.Summary).HasMaxLength(StepPollAttempt.SummaryMaxLength);
            attempt.HasIndex(a => new { a.StepRunId, a.Number });
        });

        // A espera de um callback guarda só o hash do token (RN-H30): o índice único é a busca da rota pública (RN-H36); o composto, o job de vencimento.
        builder.OwnsMany(x => x.CallbackWaits, wait =>
        {
            wait.ToTable("CallbackWaits");
            wait.WithOwner().HasForeignKey("RunId");
            wait.HasKey(w => w.Id);
            wait.Property(w => w.Id).ValueGeneratedNever();
            wait.Property(w => w.StepRunId).IsRequired();
            wait.Property(w => w.StepKey).IsRequired().HasMaxLength(100);
            wait.Property(w => w.ItemIndex);
            wait.Property(w => w.Revision).IsRequired();
            wait.Property(w => w.TokenHash).IsRequired().HasMaxLength(64);
            wait.Property(w => w.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
            wait.Property(w => w.CreatedAtUtc).IsRequired();
            wait.Property(w => w.ExpiresAtUtc).IsRequired();
            wait.Property(w => w.Extensions).IsRequired();
            wait.Property(w => w.MaxExtensions).IsRequired();
            wait.Property(w => w.FollowOnExpire).IsRequired();
            wait.Property(w => w.WarnedAtUtc);
            wait.Property(w => w.Accepted).IsRequired();
            wait.Property(w => w.ConsumedAtUtc);
            wait.Property(w => w.PayloadJson);
            wait.Property(w => w.ReceivedManually).IsRequired();
            wait.Property(w => w.ReceivedBy).HasMaxLength(100);
            wait.HasIndex(w => w.TokenHash).IsUnique();
            wait.HasIndex(w => new { w.Status, w.ExpiresAtUtc });
        });

        builder.OwnsMany(x => x.ConditionEvaluations, evaluation =>
        {
            evaluation.ToTable("ConditionEvaluations");
            evaluation.WithOwner().HasForeignKey("RunId");
            evaluation.HasKey(e => e.Id);
            evaluation.Property(e => e.Id).ValueGeneratedNever();
            evaluation.Property(e => e.StepRunId).IsRequired();
            evaluation.Property(e => e.LinkIndex).IsRequired();
            evaluation.Property(e => e.Kind).IsRequired().HasConversion<string>().HasMaxLength(20);
            evaluation.Property(e => e.Result).IsRequired();
            evaluation.Property(e => e.Reason);
            evaluation.Property(e => e.EvaluatedAtUtc).IsRequired();
        });
    }
}
