using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Domain.Modules.Secret.Services;

/// <summary>Referências <c>{segredos.NOME}</c> numa instrução.</summary>
public static partial class SecretReferences
{
    [GeneratedRegex(@"\{segredos\.([A-Z][A-Z0-9_]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static string Placeholder(string name) => "{segredos." + name + "}";

    /// <summary>Nomes referenciados, sem repetição e na ordem em que aparecem.</summary>
    public static IReadOnlyList<string> Extract(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        return Pattern().Matches(text)
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Troca cada referência pelo valor correspondente; referências sem valor ficam como estão.</summary>
    public static string Replace(string text, IReadOnlyDictionary<string, string> values)
        => Pattern().Replace(text, match =>
            values.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);
}
