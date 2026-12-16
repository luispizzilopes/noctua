using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;

/// <summary>
/// Regra única para o identificador de modelo que vira argumento do CLI (<c>--model</c>). Precisa começar com
/// letra ou número: um valor que começa com "-" seria lido como outra opção (por exemplo, a que ignora permissões).
/// </summary>
public static partial class ClaudeModelName
{
    public const int MaxLength = 100;

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._:/\[\]\-]{0,99}\z")]
    private static partial Regex Pattern();

    public static bool IsValid(string? model) => model is not null && Pattern().IsMatch(model);
}
