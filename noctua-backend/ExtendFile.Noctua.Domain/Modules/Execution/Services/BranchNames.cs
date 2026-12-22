using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>Nome da branch em que uma etapa de código trabalha (RN-S21), com o sufixo de refação quando a etapa é retomada (RN-E14).</summary>
public static partial class BranchNames
{
    /// <summary><c>noctua/&lt;automação&gt;/&lt;data&gt;[-&lt;item&gt;][-r&lt;N&gt;]</c>; o sufixo só aparece da segunda vez em diante.</summary>
    public static string Build(string automationName, DateTime localNow, int? itemIndex, string? item, int redoIndex = 1)
    {
        var name = $"noctua/{Slug(automationName, 40)}/{localNow.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)}";
        if (itemIndex is { } index)
            name += "-" + (item is { Length: > 0 } ? Slug(item, 30) : (index + 1).ToString(CultureInfo.InvariantCulture));

        return redoIndex > 1 ? $"{name}-r{redoIndex}" : name;
    }

    /// <summary>
    /// Quantas vezes a etapa (e o item) rodou de verdade na cadeia de retomadas, contando a execução atual: 1 na original,
    /// 2 na primeira retomada, 3 na seguinte. Passagens reaproveitadas não contam, pois não rodaram.
    /// </summary>
    /// <param name="chain">A execução atual e, em seguida, as de que ela descende pelas retomadas.</param>
    public static int RedoIndex(string stepKey, int? itemIndex, IEnumerable<Run> chain)
        => Math.Max(1, chain.Count(run => run.StepRuns.Any(s => s.StepKey == stepKey && s.ItemIndex == itemIndex && s.State != StepRunState.Reused)));

    /// <summary>Minúsculas, sem acentos, só letras, números e hífens.</summary>
    public static string Slug(string text, int maxLength)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var plain = new string(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
        var slug = NonAlphanumeric().Replace(plain.ToLowerInvariant(), "-").Trim('-');
        if (slug.Length > maxLength)
            slug = slug[..maxLength].Trim('-');

        return slug.Length == 0 ? "automacao" : slug;
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonAlphanumeric();
}
