using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>
/// Lê, da ajuda do CLI instalado, os apelidos de modelo que ele aceita (ex.: "(e.g. 'fable', 'opus', or 'sonnet')").
/// Assim a lista acompanha a versão instalada e o Noctua não mantém lista fixa de modelos (RN-M03).
/// </summary>
public static partial class ClaudeHelpParser
{
    [GeneratedRegex(@"\(e\.g\.[^)]*\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Examples();

    [GeneratedRegex(@"'([A-Za-z][A-Za-z0-9._\-]*)'")]
    private static partial Regex Quoted();

    public static IReadOnlyList<string> ParseModelAliases(string? help)
    {
        if (string.IsNullOrWhiteSpace(help))
            return [];

        var description = ModelOptionDescription(help);
        if (description is null)
            return [];

        // Prefere o trecho "(e.g. ...)"; sem ele, usa todo texto entre aspas simples da descrição.
        var scope = Examples().Match(description) is { Success: true } examples ? examples.Value : description;

        return Quoted().Matches(scope)
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Texto da descrição de <c>--model</c>, juntando as linhas de continuação.</summary>
    private static string? ModelOptionDescription(string help)
    {
        var lines = help.Replace("\r\n", "\n").Split('\n');
        var start = Array.FindIndex(lines, line => line.TrimStart().StartsWith("--model ", StringComparison.Ordinal));
        if (start < 0)
            return null;

        var parts = new List<string> { lines[start].TrimStart()[("--model ".Length)..] };
        for (var i = start + 1; i < lines.Length; i++)
        {
            // A próxima opção começa com "-" na margem; a continuação é indentada com texto.
            var trimmed = lines[i].TrimStart();
            if (trimmed.Length == 0 || trimmed.StartsWith('-'))
                break;
            parts.Add(trimmed);
        }

        return string.Join(' ', parts);
    }
}
