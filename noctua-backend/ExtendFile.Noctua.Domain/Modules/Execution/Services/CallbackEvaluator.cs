using System.Text.Json;
using System.Text.Json.Nodes;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>Avalia a condição de falha do callback sobre o que chegou (RN-H34). Puro, sem I/O.</summary>
public static class CallbackEvaluator
{
    /// <param name="body">O corpo como JSON (texto puro vira string; nulo se vazio).</param>
    public static bool Failed(StepCallback callback, CallbackPayload payload, JsonNode? body)
    {
        if (callback.FailureConditions.Count == 0)
            return false;

        var root = new JsonObject
        {
            ["corpo"] = body?.DeepClone(),
            ["cabecalhos"] = new JsonObject(payload.Headers.Select(h => KeyValuePair.Create(h.Key.ToLowerInvariant(), (JsonNode?)JsonValue.Create(h.Value)))),
            ["query"] = new JsonObject(payload.Query.Select(q => KeyValuePair.Create(q.Key, (JsonNode?)JsonValue.Create(q.Value))))
        };
        var element = JsonSerializer.SerializeToElement(root);
        return callback.FailureConditions.Any(c => PollEvaluator.Holds(c, element));
    }
}
