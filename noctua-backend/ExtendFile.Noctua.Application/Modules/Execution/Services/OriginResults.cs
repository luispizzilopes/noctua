using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

/// <summary>O resultado final de uma execução, como o gatilho encadeado o enxerga: condição e variáveis <c>origem.*</c>.</summary>
public sealed record OriginResult(StepResultView View, IReadOnlyDictionary<string, string> Variables);

public static class OriginResults
{
    /// <summary>Estados em que a execução chegou a rodar até o fim do caminho: só esses encadeiam (cancelada, rejeitada, expirada e pulada, não).</summary>
    public static bool Chains(RunState state)
        => state is RunState.Completed or RunState.CompletedWithoutAction or RunState.CompletedWithFailures or RunState.Failed;

    public static OriginResult Of(Run origin)
    {
        // O "resultado final" é o retorno da última etapa que devolveu algo (com a versão editada na aprovação, se houver).
        var outputs = RunOutputs.Latest(origin);
        var lastKey = origin.StepRuns
            .Where(s => s.State is StepRunState.Succeeded or StepRunState.NothingFound or StepRunState.Reused && s.Output is not null)
            .OrderBy(s => s.StartedAtUtc).Select(s => s.StepKey).LastOrDefault();
        var output = lastKey is null ? null : outputs.GetValueOrDefault(lastKey);

        var status = origin.State switch
        {
            RunState.CompletedWithoutAction => StatusConditionValue.NothingFound,
            RunState.Failed => StatusConditionValue.Failure,
            _ => StatusConditionValue.Success
        };

        var variables = new Dictionary<string, string>
        {
            ["origem.resumo"] = output?.Summary ?? origin.Reason ?? string.Empty,
            ["origem.estado"] = origin.State.ToString()
        };

        if (output is not null)
        {
            try
            {
                using var fields = JsonDocument.Parse(string.IsNullOrWhiteSpace(output.FieldsJson) ? "{}" : output.FieldsJson);
                foreach (var field in fields.RootElement.EnumerateObject())
                    variables[$"origem.campos.{field.Name}"] = field.Value.ValueKind == JsonValueKind.String ? field.Value.GetString() ?? "" : field.Value.GetRawText();
            }
            catch (JsonException)
            {
                // Campos ilegíveis: só o resumo e o estado.
            }
        }

        return new OriginResult(new StepResultView(status, output), variables);
    }
}
