using ExtendFile.Noctua.Application.Modules.Portability.Format;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Portability.Services;

/// <summary>Monta o resumo completo que a pessoa revisa antes de confirmar a importação (RN-A14).</summary>
public static class ImportSummaryBuilder
{
    public static ImportAnalysisResponse Build(ImportPlan plan)
    {
        var file = plan.File;
        return new ImportAnalysisResponse(
            file.FormatVersion, file.NoctuaVersion, file.Author, file.ExportedAt, plan.Hash,
            plan.Automations.Select(Summarize).ToList(),
            plan.Profiles.Select(p => new ImportProfileSummary(p.Source.Name, p.Source.Model, p.Source.FallbackModel,
                p.Conflict ? new ImportConflict(p.Existing!.Name, [ImportAction.UseExisting, ImportAction.Copy, ImportAction.Replace]) : null)).ToList(),
            plan.Boards.Select(b => new ImportBoardSummary(b.Source.Name, b.Source.Columns ?? [],
                b.Conflict ? new ImportConflict(b.Existing!.Name, [ImportAction.UseExisting, ImportAction.Copy]) : null)).ToList(),
            plan.Warnings,
            plan.Folders.Select(f => new ImportFolderSummary(f.Path, f.IsNew)).ToList());
    }

    private static ImportAutomationSummary Summarize(PlannedAutomation planned)
    {
        var definition = planned.Source.Definition ?? new PortableDefinition();
        var steps = (definition.Steps ?? []).Select(step => new ImportStepSummary(
            step.Key, step.Name, step.ActionType, step.Instruction ?? string.Empty, step.ModelProfile, step.Workspace,
            step.Permissions ?? ActionTypeCatalog.Get(step.ActionType).Permissions,
            step.Unrestricted, step.Optional, step.Repeat is not null, step.Links?.Count ?? 0,
            step.ActionType == ActionType.Http ? step.Http : step.ActionType == ActionType.HttpPolling ? step.Polling?.Poll : step.ActionType == ActionType.HttpCallback ? step.Callback?.Request : null)).ToList();

        return new ImportAutomationSummary(
            planned.Source.Name.Trim(),
            definition.Description,
            definition.Tags ?? [],
            definition.Variables ?? [],
            definition.ModelProfile,
            definition.Destination,
            steps,
            (definition.Triggers ?? []).Select(t => new ImportTriggerSummary(t.Schedule.Type, Describe(t))).ToList(),
            planned.Pendencies.Select(p => new PortablePendency(p.Kind, p.Key, p.Expects, p.StepKeys)).ToList(),
            steps.SelectMany(s => s.Permissions.AllowedCommands).Distinct().ToList(),
            steps.SelectMany(s => s.Permissions.AllowedSites).Distinct().ToList(),
            steps.SelectMany(s => s.Permissions.AllowedMcpServers).Distinct().ToList(),
            steps.Where(s => s.Unrestricted).Select(s => s.Name).ToList(),
            planned.Conflict ? new ImportConflict(planned.Existing!.Name, [ImportAction.Copy, ImportAction.Replace]) : null,
            planned.Warnings,
            definition.Folder);
    }

    private static string Describe(PortableTrigger trigger)
    {
        var schedule = trigger.Schedule;
        return schedule.Type switch
        {
            TriggerType.Interval => $"A cada {schedule.EveryMinutes} min" + (schedule.WindowStart is null ? "" : $", das {schedule.WindowStart} às {schedule.WindowEnd}"),
            TriggerType.FixedTimes => "Às " + string.Join(", ", schedule.Times ?? []),
            TriggerType.OneTime => $"Uma vez, em {schedule.RunAtUtc:yyyy-MM-dd HH:mm} UTC",
            TriggerType.Cron => $"Cron {schedule.CronExpression}",
            TriggerType.Chained => $"Ao terminar \"{trigger.SourceAutomation}\"",
            _ => "Manual"
        };
    }
}
