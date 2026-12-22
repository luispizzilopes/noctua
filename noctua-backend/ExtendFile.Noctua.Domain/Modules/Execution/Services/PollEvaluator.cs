using System.Text.Json;
using System.Text.Json.Nodes;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

public enum PollDecision
{
    /// <summary>Nenhuma condição verdadeira: agenda a próxima consulta.</summary>
    Continue = 1,
    Success = 2,
    Failure = 3
}

/// <summary>O que o avaliador lê de uma resposta de consulta. <paramref name="Body"/> é o JSON; texto puro vira string.</summary>
public sealed record PollResponse(int Status, IReadOnlyDictionary<string, string> Headers, JsonNode? Body);

/// <summary>
/// Decide o que uma consulta significa e quando é a próxima (RN-H19, RN-H20). Puro, sem I/O. Ordem: falha, sucesso, continuar;
/// as condições de falha valem por "ou" e as de sucesso por "e". Campo ausente ou ilegível torna a condição falsa, nunca erro.
/// </summary>
public static class PollEvaluator
{
    public static PollDecision Decide(StepPolling polling, PollResponse response)
    {
        var root = new JsonObject
        {
            ["status"] = response.Status,
            ["cabecalhos"] = new JsonObject(response.Headers.Select(h => KeyValuePair.Create(h.Key.ToLowerInvariant(), (JsonNode?)JsonValue.Create(h.Value)))),
            ["corpo"] = response.Body?.DeepClone()
        };
        var element = JsonSerializer.SerializeToElement(root);

        if (polling.Failure.Any(c => Holds(c, element)))
            return PollDecision.Failure;

        if (polling.Success.Count > 0 && polling.Success.All(c => Holds(c, element)))
            return PollDecision.Success;

        return PollDecision.Continue;
    }

    /// <summary>Espera até a próxima consulta, depois da <paramref name="attemptsDone"/>-ésima sem decisão (fixa ou exponencial, com teto) e, se houver, <c>Retry-After</c>.</summary>
    public static TimeSpan NextDelay(StepPolling polling, int attemptsDone, TimeSpan? retryAfter = null)
    {
        var delay = polling.Interval;
        if (polling.Backoff == PollBackoff.Exponential)
        {
            var exponent = Math.Clamp(attemptsDone - 1, 0, 20);
            var ceiling = polling.Interval > StepPolling.BackoffCeiling ? polling.Interval : StepPolling.BackoffCeiling;
            var grown = TimeSpan.FromTicks(polling.Interval.Ticks * (long)Math.Pow(StepPolling.BackoffFactor, exponent));
            delay = grown > ceiling ? ceiling : grown;
        }

        return retryAfter is { } asked && asked > delay ? asked : delay;
    }

    /// <summary>A condição vale para o documento (<c>status</c>, <c>cabecalhos</c>, <c>corpo</c>...)? Campo ausente é falso, nunca erro.</summary>
    public static bool Holds(Condition condition, JsonElement root)
        => FieldConditionEvaluator.EvaluateValue(condition, Lookup(root, condition.Field ?? string.Empty));

    /// <summary>Caminho com pontos (<c>corpo.itens.0.nome</c>); ausente = nulo.</summary>
    private static JsonElement? Lookup(JsonElement root, string path)
    {
        var current = root;
        foreach (var segment in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.ValueKind == JsonValueKind.Object)
            {
                if (!current.TryGetProperty(segment, out var next))
                {
                    // Cabeçalhos são guardados em minúsculas: o nome na condição não distingue maiúsculas.
                    var match = current.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, segment, StringComparison.OrdinalIgnoreCase));
                    if (match.Value.ValueKind == JsonValueKind.Undefined)
                        return null;
                    next = match.Value;
                }

                current = next;
            }
            else if (current.ValueKind == JsonValueKind.Array && int.TryParse(segment, out var index) && index >= 0 && index < current.GetArrayLength())
                current = current[index];
            else
                return null;
        }

        return current;
    }
}
