using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// Serviço de domínio puro (sem I/O): segue a primeira saída da etapa cuja condição é verdadeira, na ordem definida; saída
/// sem condição é sempre verdadeira e "caso contrário" vale quando nenhuma anterior foi. As condições já foram avaliadas
/// (e guardadas no <see cref="Run"/>) pela Application; condição sem avaliação conta como falsa. Também decide o estado final.
/// </summary>
public class NextStepResolver : INextStepResolver
{
    public NextAction Resolve(AutomationDocument definition, Run run, NextStepContext context)
    {
        var last = run.LastStepRun;
        var fromKey = context.FromStepKey ?? last?.StepKey;
        var from = fromKey is null ? null : RunFlow.FindStep(definition, fromKey);
        var links = from?.Links ?? [];
        var evaluations = (context.StepRunId ?? last?.Id) is { } stepRunId ? run.EvaluationsFor(stepRunId) : [];

        var chosen = Choose(links, evaluations);
        if (chosen is null)
        {
            // Sem saídas = o fim do caminho. Com saídas, mas nenhuma verdadeira = "Concluída sem ação" (RN-S06).
            return links.Count == 0
                ? Finish(run, noAction: false, reason: null)
                : Finish(run, noAction: true, reason: $"nenhuma condição verdadeira após {from!.Name}");
        }

        if (chosen.RequiresApproval)
            return NextAction.RequestApproval(chosen.To, chosen.ApprovalPolicy);

        return Timing(chosen, context);
    }

    private static LinkDocument? Choose(IReadOnlyList<LinkDocument> links, IReadOnlyList<Entities.ConditionEvaluation> evaluations)
    {
        for (var index = 0; index < links.Count; index++)
        {
            var link = links[index];
            if (link.Condition is null || link.Condition.Kind == ConditionKind.Otherwise)
                return link;

            if (evaluations.FirstOrDefault(e => e.LinkIndex == index)?.Result == true)
                return link;
        }

        return null;
    }

    /// <summary>
    /// Atraso: espera agora + atraso. Horário de início: espera até a próxima ocorrência no fuso da automação; se já passou
    /// no dia em que a etapa terminou, segue na hora (RN-S07).
    /// </summary>
    private static NextAction Timing(LinkDocument link, NextStepContext context)
    {
        if (link.Timing is { DelayMinutes: { } delay })
            return NextAction.Wait(link.To, context.NowUtc.AddMinutes(delay));

        if (link.Timing is { StartAt: { } startAt } && ClockTime.TryParse(startAt, out var time))
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(context.NowUtc, context.TimeZone);
            var target = DateTime.SpecifyKind(local.Date + time.ToTimeSpan(), DateTimeKind.Unspecified);
            if (target > local)
                return NextAction.Wait(link.To, TimeZoneInfo.ConvertTimeToUtc(target, context.TimeZone));
        }

        return NextAction.RunStep(link.To);
    }

    private static NextAction Finish(Run run, bool noAction, string? reason)
    {
        var processed = run.ItemRuns.Where(i => i.State is ItemRunState.Succeeded or ItemRunState.Failed).ToList();

        if (processed.Count > 0 && processed.All(i => i.State == ItemRunState.Failed))
            return NextAction.Finish(RunState.Failed, "todos os itens falharam");

        if (run.HadOptionalFailure || processed.Any(i => i.State == ItemRunState.Failed))
            return NextAction.Finish(RunState.CompletedWithFailures, reason);

        return noAction
            ? NextAction.Finish(RunState.CompletedWithoutAction, reason)
            : NextAction.Finish(RunState.Completed);
    }
}
