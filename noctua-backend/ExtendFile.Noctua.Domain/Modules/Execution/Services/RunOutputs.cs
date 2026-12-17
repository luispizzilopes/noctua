using System.Text.Json;
using System.Text.Json.Nodes;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// O retorno de cada etapa disponível para as seguintes (RN-S04): o da passagem mais recente, já com a versão editada na
/// aprovação, se houver (RN-S08), e, para a etapa que abre uma repetição, o campo <c>itens</c> com o resultado de cada item
/// (RN-S19).
/// </summary>
public static class RunOutputs
{
    public const string ItemsField = "itens";

    public static IReadOnlyDictionary<string, StepOutput> Latest(Run run)
    {
        var outputs = new Dictionary<string, StepOutput>();

        foreach (var stepRun in run.StepRuns
                     .Where(s => s.State is StepRunState.Succeeded or StepRunState.NothingFound or StepRunState.Reused)
                     .OrderBy(s => s.StartedAtUtc))
        {
            var edited = run.OutputVersions.Where(v => v.StepRunId == stepRun.Id).OrderByDescending(v => v.Version).FirstOrDefault();
            var output = edited?.Output ?? stepRun.Output;
            if (output is not null)
                outputs[stepRun.StepKey] = output;
        }

        // A lista de itens só vale depois que o bloco termina; dentro dele, cada etapa vê o resultado do item atual.
        foreach (var key in run.ItemRuns.Select(i => i.RepeatStepKey).Distinct().Where(k => k != run.ActiveRepeatStepKey))
        {
            var current = outputs.GetValueOrDefault(key) ?? new StepOutput(string.Empty);
            outputs[key] = current with { FieldsJson = WithItems(current.FieldsJson, Items(run, key)) };
        }

        return outputs;
    }

    /// <summary>O resultado de cada item da repetição, na ordem da lista, incluindo os "não processados" (RN-S18).</summary>
    public static JsonArray Items(Run run, string repeatStepKey)
    {
        var items = new JsonArray();
        foreach (var item in run.ItemRuns.Where(i => i.RepeatStepKey == repeatStepKey).OrderBy(i => i.Index))
        {
            JsonNode? fields = null;
            if (!string.IsNullOrWhiteSpace(item.FieldsJson))
            {
                try
                {
                    fields = JsonNode.Parse(item.FieldsJson);
                }
                catch (JsonException)
                {
                    // Campos corrompidos não derrubam a lista.
                }
            }

            items.Add(new JsonObject
            {
                ["indice"] = item.Index + 1,
                ["item"] = item.Value,
                ["estado"] = item.State switch
                {
                    ItemRunState.Succeeded => "sucesso",
                    ItemRunState.Failed => "falha",
                    ItemRunState.NotProcessed => "nao_processado",
                    _ => "pendente"
                },
                ["resumo"] = item.Summary,
                ["campos"] = fields,
                ["falha"] = item.FailureMessage
            });
        }

        return items;
    }

    private static string WithItems(string fieldsJson, JsonArray items)
    {
        JsonObject fields;
        try
        {
            fields = JsonNode.Parse(string.IsNullOrWhiteSpace(fieldsJson) ? "{}" : fieldsJson) as JsonObject ?? new JsonObject();
        }
        catch (JsonException)
        {
            fields = new JsonObject();
        }

        fields[ItemsField] = items;
        return fields.ToJsonString();
    }
}
