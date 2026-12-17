using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Conditions;

/// <param name="Usage">Consumo das perguntas ao Claude; entra na etapa de origem (RN-M06).</param>
public sealed record EvaluationBatch(IReadOnlyList<EvaluationRecord> Records, StepUsage? Usage)
{
    public static EvaluationBatch Empty { get; } = new([], null);
}

/// <summary>
/// Avalia as condições das saídas de uma etapa na ordem definida e <b>para na primeira verdadeira</b>, para não gastar
/// chamadas ao Claude à toa (RN-S14, RN-S15). "Caso contrário" não é avaliada: vale quando nenhuma anterior foi.
/// </summary>
public class ConditionEvaluationService
{
    private readonly IReadOnlyDictionary<ConditionKind, IConditionEvaluator> _evaluators;

    public ConditionEvaluationService(IEnumerable<IConditionEvaluator> evaluators)
    {
        _evaluators = evaluators.ToDictionary(e => e.Kind);
    }

    public async Task<EvaluationBatch> EvaluateAsync(StepDocument step, StepResultView result, CancellationToken cancellationToken)
    {
        var links = step.Links ?? [];
        var records = new List<EvaluationRecord>();
        StepUsage? usage = null;

        for (var index = 0; index < links.Count; index++)
        {
            var condition = links[index].Condition;
            if (condition is null || condition.Kind == ConditionKind.Otherwise)
                break;

            var outcome = await _evaluators[condition.Kind].EvaluateAsync(condition, result, cancellationToken);
            records.Add(new EvaluationRecord(index, condition.Kind, outcome.Result, outcome.Reason));
            usage = Add(usage, outcome.Usage);

            if (outcome.Result)
                break;
        }

        return new EvaluationBatch(records, usage);
    }

    private static StepUsage? Add(StepUsage? a, StepUsage? b)
        => a is null ? b : b is null ? a : new StepUsage(
            a.DurationMs + b.DurationMs, a.InputTokens + b.InputTokens, a.OutputTokens + b.OutputTokens,
            a.CacheReadTokens + b.CacheReadTokens, a.CacheCreationTokens + b.CacheCreationTokens, null);
}
