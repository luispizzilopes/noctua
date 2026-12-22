using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// O que uma retomada faz: onde a nova execução começa (<see cref="StartStepKey"/>), quais etapas do caminho original ela
/// reaproveita e se a etapa escolhida está dentro de uma repetição por item (RN-E12, RN-E13).
/// </summary>
/// <param name="FromStepKey">A etapa que o usuário escolheu.</param>
/// <param name="StartStepKey">Onde a execução de fato começa: a escolhida ou, dentro de uma repetição, o início do bloco (RN-S17).</param>
/// <param name="ReusedStepKeys">As etapas do caminho original que ficam antes do ponto de partida, na ordem em que rodaram.</param>
/// <param name="ReusedStepRuns">As passagens a copiar: a mais recente de cada etapa e item, com a saída que valeu para as seguintes.</param>
/// <param name="ReusedItems">Os itens das repetições que já tinham terminado antes do ponto de partida.</param>
public sealed record ResumePlan(
    string FromStepKey, string StartStepKey, bool InsideRepeat, IReadOnlyList<string> ReusedStepKeys,
    IReadOnlyList<ReusedStepRun> ReusedStepRuns, IReadOnlyList<ItemRun> ReusedItems);

/// <param name="Output">A saída que valeu para as etapas seguintes: a última versão, com a edição da aprovação, se houve (RN-S08).</param>
public sealed record ReusedStepRun(StepRun Source, StepOutput? Output);

/// <summary>
/// Caminho percorrido por uma execução e o cálculo da retomada a partir de uma de suas etapas. O caminho vem das passagens
/// registradas (e não da definição), porque com ramos e condições nem toda etapa da definição foi alcançada.
/// </summary>
public static class RunResume
{
    /// <summary>As etapas que a execução percorreu, na ordem em que começaram, sem repetir (as tentativas e os itens contam uma vez).</summary>
    public static List<string> TraveledPath(Run run)
        => run.StepRuns.OrderBy(s => s.StartedAtUtc).Select(s => s.StepKey).Distinct().ToList();

    /// <summary>As etapas do bloco de repetição que abre em <paramref name="start"/>, até a etapa que o fecha (RN-S17).</summary>
    public static IReadOnlySet<string> BlockSteps(AutomationDocument definition, StepDocument start)
    {
        var end = EndOf(start);
        var members = new HashSet<string>();
        var pending = new Queue<string>([start.Key]);
        while (pending.Count > 0)
        {
            var key = pending.Dequeue();
            if (!members.Add(key) || key == end)
                continue;

            foreach (var link in RunFlow.FindStep(definition, key)?.Links ?? [])
                pending.Enqueue(link.To);
        }

        return members;
    }

    public static string EndOf(StepDocument start)
        => string.IsNullOrWhiteSpace(start.Repeat?.EndStepKey) ? start.Key : start.Repeat!.EndStepKey!;

    /// <summary>Calcula a retomada de <paramref name="original"/> a partir de <paramref name="fromStepKey"/>, ou recusa o pedido.</summary>
    public static ErrorOr<ResumePlan> Plan(Run original, AutomationDocument definition, string fromStepKey)
    {
        if (!original.IsFinal)
            return RunErrors.NotFinal;

        var path = TraveledPath(original);
        if (!path.Contains(fromStepKey))
            return RunErrors.StepNotReached(fromStepKey);
        if (RunFlow.FindStep(definition, fromStepKey) is null)
            return RunErrors.StepMissing(fromStepKey);

        // Dentro de um bloco de repetição só se retoma no início do bloco, nunca no meio (RN-S17).
        var block = (definition.Steps ?? [])
            .Where(s => s.Repeat is not null && path.Contains(s.Key) && BlockSteps(definition, s).Contains(fromStepKey))
            .OrderBy(s => path.IndexOf(s.Key))
            .FirstOrDefault();
        var startKey = block?.Key ?? fromStepKey;

        var reusedKeys = path.Take(path.IndexOf(startKey)).ToList();
        var reusedSet = reusedKeys.ToHashSet();

        var reused = original.StepRuns
            .Where(s => reusedSet.Contains(s.StepKey) && s.State is StepRunState.Succeeded or StepRunState.NothingFound or StepRunState.Reused)
            .GroupBy(s => (s.StepKey, s.ItemIndex))
            .Select(g => g.OrderBy(s => s.StartedAtUtc).Last())
            .OrderBy(s => reusedKeys.IndexOf(s.StepKey)).ThenBy(s => s.ItemIndex)
            .Select(s => new ReusedStepRun(s, EffectiveOutput(original, s)))
            .ToList();

        var items = original.ItemRuns.Where(i => reusedSet.Contains(i.RepeatStepKey)).OrderBy(i => i.RepeatStepKey).ThenBy(i => i.Index).ToList();

        return new ResumePlan(fromStepKey, startKey, block is not null, reusedKeys, reused, items);
    }

    /// <summary>A saída que as etapas seguintes viram: a última versão registrada (com a edição da aprovação) ou a original.</summary>
    public static StepOutput? EffectiveOutput(Run run, StepRun stepRun)
        => run.OutputVersions.Where(v => v.StepRunId == stepRun.Id).OrderByDescending(v => v.Version).FirstOrDefault()?.Output ?? stepRun.Output;
}
