using System.Globalization;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;

/// <summary>O resultado da etapa de origem que as condições das saídas examinam.</summary>
/// <param name="Output">Nulo quando a etapa falhou (etapa opcional).</param>
public sealed record StepResultView(StatusConditionValue Status, StepOutput? Output);

public sealed record ConditionOutcome(bool Result, string? Reason = null, StepUsage? Usage = null);

/// <summary>Uma estratégia de avaliação por tipo de condição (Strategy). As puras vivem no Domain; a de linguagem natural, na Application.</summary>
public interface IConditionEvaluator
{
    ConditionKind Kind { get; }

    Task<ConditionOutcome> EvaluateAsync(Condition condition, StepResultView result, CancellationToken cancellationToken);
}

/// <summary>Condição por status da etapa anterior: sucesso, falha ou nada encontrado (RN-S05).</summary>
public sealed class StatusConditionEvaluator : IConditionEvaluator
{
    public ConditionKind Kind => ConditionKind.Status;

    public Task<ConditionOutcome> EvaluateAsync(Condition condition, StepResultView result, CancellationToken cancellationToken)
        => Task.FromResult(new ConditionOutcome(condition.Status == result.Status));
}

/// <summary>
/// Condição por campo do retorno, com =, ≠, &gt;, ≥, &lt;, ≤, contém, vazio e não vazio (RN-S05). Números comparam como
/// números; o resto, como texto sem distinção de maiúsculas. Campo ausente conta como vazio e nunca satisfaz os demais.
/// </summary>
public sealed class FieldConditionEvaluator : IConditionEvaluator
{
    public ConditionKind Kind => ConditionKind.Field;

    public Task<ConditionOutcome> EvaluateAsync(Condition condition, StepResultView result, CancellationToken cancellationToken)
        => Task.FromResult(new ConditionOutcome(Evaluate(condition, result.Output)));

    public static bool Evaluate(Condition condition, StepOutput? output)
        => EvaluateValue(condition, Lookup(output, condition.Field ?? string.Empty));

    /// <summary>Aplica o operador da condição a um valor já lido (nulo = campo ausente). Reaproveitada pelo polling (RN-H19).</summary>
    public static bool EvaluateValue(Condition condition, JsonElement? value)
    {
        var expected = condition.Value ?? string.Empty;

        return condition.Operator switch
        {
            ConditionOperator.IsEmpty => IsEmpty(value),
            ConditionOperator.IsNotEmpty => !IsEmpty(value),
            _ when value is null => false,
            ConditionOperator.Equals => AreEqual(value.Value, expected),
            ConditionOperator.NotEquals => !AreEqual(value.Value, expected),
            ConditionOperator.GreaterThan => Compare(value.Value, expected) is > 0,
            ConditionOperator.GreaterThanOrEqual => Compare(value.Value, expected) is >= 0,
            ConditionOperator.LessThan => Compare(value.Value, expected) is < 0,
            ConditionOperator.LessThanOrEqual => Compare(value.Value, expected) is <= 0,
            ConditionOperator.Contains => Contains(value.Value, expected),
            _ => false
        };
    }

    private static JsonElement? Lookup(StepOutput? output, string field)
    {
        if (output is null)
            return null;

        if (field == "resumo")
            return JsonSerializer.SerializeToElement(output.Summary);

        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(output.FieldsJson) ? "{}" : output.FieldsJson);
            return document.RootElement.TryGetProperty(field, out var found) ? found.Clone() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsEmpty(JsonElement? value) => value is not { } element || element.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => true,
        JsonValueKind.String => string.IsNullOrWhiteSpace(element.GetString()),
        JsonValueKind.Array => element.GetArrayLength() == 0,
        JsonValueKind.Object => !element.EnumerateObject().Any(),
        _ => false
    };

    private static string AsText(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString() ?? string.Empty,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => element.GetRawText()
    };

    private static bool TryNumber(string text, out double number)
        => double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out number);

    private static bool AreEqual(JsonElement value, string expected)
    {
        if (value.ValueKind == JsonValueKind.Array)
            return false;   // comparar uma lista inteira com um valor não faz sentido; use "contém"

        var text = AsText(value);
        if (TryNumber(text, out var left) && TryNumber(expected, out var right))
            return left == right;

        return string.Equals(text.Trim(), expected.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static int? Compare(JsonElement value, string expected)
        => value.ValueKind is JsonValueKind.Array or JsonValueKind.Object || !TryNumber(AsText(value), out var left) || !TryNumber(expected, out var right)
            ? null
            : left.CompareTo(right);

    private static bool Contains(JsonElement value, string expected)
    {
        if (value.ValueKind == JsonValueKind.Array)
            return value.EnumerateArray().Any(item => AsText(item).Contains(expected, StringComparison.OrdinalIgnoreCase));

        return AsText(value).Contains(expected, StringComparison.OrdinalIgnoreCase);
    }
}
