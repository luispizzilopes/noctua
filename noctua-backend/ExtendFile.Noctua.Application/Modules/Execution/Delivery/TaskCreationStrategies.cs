using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Delivery;

/// <summary>
/// Decide <b>quais</b> tarefas existem a cada evento da execução, conforme o modo da automação (RN-K03 a RN-K06). Só planeja:
/// como gravar em cada destino é de <see cref="ITaskDestination"/>.
/// </summary>
public interface ITaskCreationStrategy
{
    TaskCreationMode Mode { get; }

    DeliveryPlan Plan(DeliveryInput input);
}

/// <summary>Regras comuns: título, aprovações e a tarefa única de "exceção".</summary>
internal static class StrategyBase
{
    public const string RunKey = "run";

    public static string StepName(DeliveryInput input, string key)
        => input.Definition.Steps?.FirstOrDefault(s => s.Key == key)?.Name ?? key;

    public static string RunTitle(DeliveryInput input)
        => $"{input.Automation.Name} — {input.Run.CreatedAtUtc:dd/MM HH:mm}";

    public static List<string> Labels(DeliveryInput input)
        => input.Automation.Tags.Select(t => t.Value).Concat(input.Run.IsTest ? ["teste"] : []).ToList();

    public static string Summary(DeliveryInput input)
    {
        var text = TaskContentFactory.SummaryOf(input.Snapshot, key => StepName(input, key));

        // A aprovação pendente aparece no resumo da tarefa da execução, que é onde o usuário vai aprovar ou rejeitar (RN-K06).
        var pending = input.Run.Approvals.Where(a => a.IsPending)
            .Select(a => $"⏳ Aguardando sua aprovação antes de \"{StepName(input, a.NextStepKey)}\" (até {a.ExpiresAtUtc:dd/MM HH:mm} UTC).");

        return TaskContentFactory.Truncate(string.Join('\n', new[] { text }.Concat(pending).Where(t => t.Length > 0)), TaskContent.SummaryMaxLength);
    }

    /// <summary>Execuções puladas nunca geram tarefa; "sem ação" só com a opção ligada (RN-K05).</summary>
    public static bool Suppressed(DeliveryInput input)
        => input.Run.State == RunState.Skipped
           || (input.Run.State == RunState.CompletedWithoutAction && !input.Automation.CreateTaskWhenNoAction);

    /// <summary>A tarefa que acompanha a execução inteira (uma por execução, ou só de exceção).</summary>
    public static TaskIntent RunTask(DeliveryInput input, TaskRunState state)
        => new(RunKey, RunTitle(input), Summary(input), state, TaskContentFactory.ArtifactsOf(input.Snapshot.Artifacts), input.DefaultDestination!);

    /// <summary>Aprovação pendente sempre vira tarefa, em qualquer modo, com aprovar/rejeitar disponíveis nela (RN-K06).</summary>
    public static IEnumerable<TaskIntent> ApprovalTasks(DeliveryInput input)
    {
        if (input.DefaultDestination is null)
            yield break;

        foreach (var approval in input.Run.Approvals)
        {
            var state = approval.Decision switch
            {
                ApprovalDecision.Pending => TaskRunState.AwaitingApproval,
                ApprovalDecision.Approved or ApprovalDecision.AutoApproved => TaskRunState.Succeeded,
                ApprovalDecision.RejectedRedo => TaskRunState.Running,
                _ => TaskRunState.Cancelled
            };

            var summary = approval.Decision == ApprovalDecision.Pending
                ? $"Aguardando sua aprovação antes de \"{StepName(input, approval.NextStepKey)}\" (até {approval.ExpiresAtUtc:dd/MM HH:mm} UTC)."
                : $"Aprovação de \"{StepName(input, approval.NextStepKey)}\": {approval.Decision}.{(approval.Comment is null ? "" : " " + approval.Comment)}";

            yield return new TaskIntent(
                $"approval:{approval.Id:N}", $"Aprovar: {input.Automation.Name} → {StepName(input, approval.NextStepKey)}", summary, state,
                TaskContentFactory.ArtifactsOf(input.Snapshot.Artifacts), input.DefaultDestination);
        }
    }

    public static bool HasException(DeliveryInput input)
        => input.Run.State is RunState.Failed or RunState.CompletedWithFailures
           || input.Run.Approvals.Any(a => a.IsPending)
           || input.Snapshot.BlockedActions.Count > 0;
}

/// <summary>Uma por execução (padrão): nasce quando a execução entra na fila e é atualizada a cada passo, até o resultado final (RN-K03, RN-K09).</summary>
public sealed class PerRunStrategy : ITaskCreationStrategy
{
    public TaskCreationMode Mode => TaskCreationMode.PerRun;

    public DeliveryPlan Plan(DeliveryInput input)
    {
        if (input.DefaultDestination is null || TaskStates.For(input.Run.State) is not { } state || input.Run.State == RunState.Skipped)
            return DeliveryPlan.Empty;

        // Terminou "sem ação" e o usuário não quer tarefa para isso: a tarefa que acompanhava a execução some, se ninguém mexeu nela.
        if (StrategyBase.Suppressed(input))
            return new DeliveryPlan([], [StrategyBase.RunKey]);

        return new DeliveryPlan([StrategyBase.RunTask(input, state)], []);
    }
}

/// <summary>Uma por etapa: uma tarefa para cada etapa concluída (e uma para cada etapa que falhou de vez) (RN-K03).</summary>
public sealed class PerStepStrategy : ITaskCreationStrategy
{
    public TaskCreationMode Mode => TaskCreationMode.PerStep;

    public DeliveryPlan Plan(DeliveryInput input)
    {
        if (input.Run.State == RunState.Skipped)
            return DeliveryPlan.Empty;

        var intents = new List<TaskIntent>();

        var latest = input.Snapshot.Steps.GroupBy(s => (s.StepKey, s.ItemIndex)).Select(g => g.Last());
        foreach (var step in latest)
        {
            var destination = input.DestinationOf(step.StepKey);
            if (destination is null)
                continue;

            // Falha que ainda será tentada de novo não é resultado: só a falha final (execução terminada) vira tarefa.
            var state = step.State switch
            {
                StepRunState.Succeeded => TaskRunState.Succeeded,
                StepRunState.NothingFound when input.Automation.CreateTaskWhenNoAction => TaskRunState.CompletedWithoutAction,
                StepRunState.Failed when input.Run.State.IsFinal() => TaskRunState.Failed,
                _ => (TaskRunState?)null
            };
            if (state is null)
                continue;

            var name = StrategyBase.StepName(input, step.StepKey);
            var suffix = step.ItemIndex is { } index ? $" (item {index + 1})" : "";
            var artifacts = TaskContentFactory.ArtifactsOf(input.Snapshot.Artifacts.Where(a => a.StepKey == step.StepKey));
            var summary = step.Failure ?? step.Summary;

            intents.Add(new TaskIntent(
                $"step:{step.StepKey}:{step.ItemIndex}", $"{input.Automation.Name} — {name}{suffix}", summary, state.Value, artifacts, destination));
        }

        intents.AddRange(StrategyBase.ApprovalTasks(input));
        return new DeliveryPlan(intents, []);
    }
}

/// <summary>
/// Uma por item encontrado: uma tarefa para cada item da repetição (ou do campo de lista escolhido), com a deduplicação
/// cuidando dos itens que reaparecem. Falha e aprovação continuam visíveis por uma tarefa da execução (RN-K03, RN-K06).
/// </summary>
public sealed class PerItemStrategy : ITaskCreationStrategy
{
    public const int MaxItemsFromField = 50;

    public TaskCreationMode Mode => TaskCreationMode.PerItem;

    public DeliveryPlan Plan(DeliveryInput input)
    {
        if (input.DefaultDestination is null || input.Run.State == RunState.Skipped)
            return DeliveryPlan.Empty;

        var intents = new List<TaskIntent>();

        if (input.Run.ItemRuns.Count > 0)
            intents.AddRange(RepetitionItems(input));
        else
            intents.AddRange(FieldItems(input));

        if (StrategyBase.HasException(input) && TaskStates.For(input.Run.State) is { } state)
            intents.Add(StrategyBase.RunTask(input, state));

        intents.AddRange(StrategyBase.ApprovalTasks(input));
        return new DeliveryPlan(intents, []);
    }

    /// <summary>Itens da repetição: o estado e o PR de cada um; os "não processados" ficam só no resultado (RN-S18).</summary>
    private static IEnumerable<TaskIntent> RepetitionItems(DeliveryInput input)
    {
        foreach (var item in input.Run.ItemRuns.Where(i => i.State != ItemRunState.NotProcessed).OrderBy(i => i.RepeatStepKey).ThenBy(i => i.Index))
        {
            var destination = input.DestinationOf(item.RepeatStepKey);
            if (destination is null)
                continue;

            var state = item.State switch
            {
                ItemRunState.Succeeded => TaskRunState.Succeeded,
                ItemRunState.Failed => TaskRunState.Failed,
                _ => TaskRunState.Running
            };

            var artifacts = TaskContentFactory.ArtifactsOf(input.Snapshot.Artifacts.Where(a => a.ItemIndex == item.Index));

            yield return new TaskIntent(
                $"item:{item.RepeatStepKey}:{item.Index}", TaskContentFactory.ItemTitle(item.Value), item.FailureMessage ?? item.Summary, state, artifacts, destination);
        }
    }

    /// <summary>Sem repetição: uma tarefa por elemento da lista que a etapa escolhida retornou (RN-K03).</summary>
    private static IEnumerable<TaskIntent> FieldItems(DeliveryInput input)
    {
        if (input.Automation.ItemSourceStepKey is not { } stepKey || input.Automation.ItemSourceField is not { } field)
            yield break;

        var stepRun = input.Run.StepRuns
            .Where(s => s.StepKey == stepKey && s.State is StepRunState.Succeeded or StepRunState.NothingFound && s.Output is not null)
            .OrderBy(s => s.StartedAtUtc).LastOrDefault();
        if (stepRun is null)
            yield break;

        var destination = input.DestinationOf(stepKey);
        if (destination is null)
            yield break;

        IReadOnlyList<string> values;
        try
        {
            using var fields = JsonDocument.Parse(string.IsNullOrWhiteSpace(stepRun.Output!.FieldsJson) ? "{}" : stepRun.Output.FieldsJson);
            values = fields.RootElement.TryGetProperty(field, out var list) && list.ValueKind == JsonValueKind.Array
                ? list.EnumerateArray().Select(i => i.ValueKind == JsonValueKind.String ? i.GetString() ?? "" : i.GetRawText()).ToList()
                : [];
        }
        catch (JsonException)
        {
            yield break;
        }

        for (var index = 0; index < values.Count && index < MaxItemsFromField; index++)
        {
            var text = values[index];
            yield return new TaskIntent(
                $"item:{stepKey}:{index}", TaskContentFactory.ItemTitle(text), text.StartsWith('{') ? text : null, TaskRunState.Succeeded, [], destination);
        }
    }
}

/// <summary>Só em exceções: tarefa apenas em falha, aprovação pendente ou ação bloqueada; sucesso limpo não cria nada (RN-K03, RN-K06).</summary>
public sealed class OnlyOnExceptionsStrategy : ITaskCreationStrategy
{
    public TaskCreationMode Mode => TaskCreationMode.OnlyOnExceptions;

    public DeliveryPlan Plan(DeliveryInput input)
    {
        if (input.DefaultDestination is null || input.Run.State == RunState.Skipped || !StrategyBase.HasException(input)
            || TaskStates.For(input.Run.State) is not { } state)
            return DeliveryPlan.Empty;

        // A aprovação e a falha vivem na tarefa única da execução; os bloqueios aparecem no resumo dela.
        return new DeliveryPlan([StrategyBase.RunTask(input, state)], []);
    }
}
