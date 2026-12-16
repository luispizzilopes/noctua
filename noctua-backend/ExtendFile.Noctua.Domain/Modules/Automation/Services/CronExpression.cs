namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>
/// Validação das expressões cron de cinco campos aceitas pelos gatilhos: <c>*</c>, valores, faixas, listas e passos
/// (<c>*/5</c>, <c>1-10/2</c>), com nomes de meses e dias da semana. O cálculo das ocorrências fica em
/// <c>add-trigger-scheduling</c>.
/// </summary>
public static class CronExpression
{
    private static readonly string[] Months = ["JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"];
    private static readonly string[] Days = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"];

    private static readonly (int Min, int Max, string[]? Names, int NameBase)[] Fields =
    [
        (0, 59, null, 0),       // minuto
        (0, 23, null, 0),       // hora
        (1, 31, null, 0),       // dia do mês
        (1, 12, Months, 1),     // mês
        (0, 7, Days, 0)         // dia da semana (0 e 7 = domingo)
    ];

    public static bool IsValid(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return false;

        var parts = expression.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != Fields.Length)
            return false;

        for (var i = 0; i < parts.Length; i++)
        {
            if (!IsValidField(parts[i], Fields[i]))
                return false;
        }

        return true;
    }

    private static bool IsValidField(string field, (int Min, int Max, string[]? Names, int NameBase) spec)
        => field.Split(',').All(item => item.Length > 0 && IsValidItem(item, spec));

    private static bool IsValidItem(string item, (int Min, int Max, string[]? Names, int NameBase) spec)
    {
        var slash = item.IndexOf('/');
        var range = slash < 0 ? item : item[..slash];

        if (slash >= 0)
        {
            if (!int.TryParse(item[(slash + 1)..], out var step) || step < 1 || step > spec.Max)
                return false;
        }

        if (range == "*")
            return true;

        var dash = range.IndexOf('-');
        if (dash < 0)
            return TryValue(range, spec, out _);

        return TryValue(range[..dash], spec, out var from)
               && TryValue(range[(dash + 1)..], spec, out var to)
               && from <= to;
    }

    private static bool TryValue(string text, (int Min, int Max, string[]? Names, int NameBase) spec, out int value)
    {
        if (int.TryParse(text, out value) && text.All(char.IsAsciiDigit))
            return value >= spec.Min && value <= spec.Max;

        if (spec.Names is not null)
        {
            var index = Array.IndexOf(spec.Names, text.ToUpperInvariant());
            if (index >= 0)
            {
                value = index + spec.NameBase;
                return true;
            }
        }

        return false;
    }
}
