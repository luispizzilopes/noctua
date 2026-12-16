using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>Referência <c>{etapas.chave.campo}</c> a um resultado de etapa anterior (RN-S02).</summary>
public sealed record StepReference(string StepKey, string Field);

/// <summary>
/// Texto da instrução de uma etapa e os marcadores que ele usa: variáveis <c>{nome}</c>, <c>{item}</c>,
/// <c>{etapas.chave.campo}</c> e <c>{segredos.NOME}</c>. A substituição acontece na execução.
/// </summary>
public sealed partial record Instruction(string Text)
{
    [GeneratedRegex(@"\{([a-z][a-z0-9_]*)\}")]
    private static partial Regex VariablePattern();

    [GeneratedRegex(@"\{etapas\.([a-z][a-z0-9_]*)(?:\.([a-z][a-z0-9_]*))?[^}]*\}")]
    private static partial Regex StepPattern();

    public bool IsEmpty => string.IsNullOrWhiteSpace(Text);

    /// <summary>Nomes entre chaves que não são marcadores do sistema, sem repetição.</summary>
    public IReadOnlyList<string> Variables()
        => VariablePattern().Matches(Text ?? string.Empty)
            .Select(m => m.Groups[1].Value)
            .Where(name => !Constants.Defaults.ReservedPlaceholders.Contains(name))
            .Distinct()
            .ToList();

    public IReadOnlyList<StepReference> StepReferences()
        => StepPattern().Matches(Text ?? string.Empty)
            .Select(m => new StepReference(m.Groups[1].Value, m.Groups[2].Value))
            .Distinct()
            .ToList();

    public bool UsesItem => (Text ?? string.Empty).Contains("{item}", StringComparison.Ordinal);

    /// <summary>Troca a chave de etapa nas referências <c>{etapas.&lt;antiga&gt;.</c> pela nova.</summary>
    public static string RewriteStepKeys(string text, IReadOnlyDictionary<string, string> renames)
        => renames.Count == 0 || string.IsNullOrEmpty(text)
            ? text
            : Regex.Replace(text, @"\{etapas\.([a-z][a-z0-9_]*)", match =>
                renames.TryGetValue(match.Groups[1].Value, out var renamed) ? "{etapas." + renamed : match.Value);
}
