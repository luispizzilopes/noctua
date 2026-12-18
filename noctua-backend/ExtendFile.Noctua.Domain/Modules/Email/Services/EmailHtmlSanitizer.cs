using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Domain.Modules.Email.Services;

/// <summary>
/// Limpeza básica do HTML que uma etapa gerou para ser o corpo do e-mail: tira o que executa ou carrega algo (scripts,
/// frames, formulários, atributos <c>on*</c> e links <c>javascript:</c>). Os clientes de e-mail já ignoram scripts; isto só
/// evita mandar o que nunca deveria estar lá. Não é um sanitizador completo: o HTML continua sendo da própria automação.
/// </summary>
public static partial class EmailHtmlSanitizer
{
    [GeneratedRegex(@"<(script|iframe|object|embed|form|base|meta\s+http-equiv)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Blocks();

    [GeneratedRegex(@"</?(script|iframe|object|embed|form|base)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LooseTags();

    [GeneratedRegex(@"\s+on[a-z]+\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+)", RegexOptions.IgnoreCase)]
    private static partial Regex EventHandlers();

    [GeneratedRegex(@"(href|src)\s*=\s*(""|')\s*(javascript|vbscript|data):[^""']*\2", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptUrls();

    public static string Clean(string html)
    {
        var cleaned = Blocks().Replace(html ?? string.Empty, string.Empty);
        cleaned = LooseTags().Replace(cleaned, string.Empty);
        cleaned = EventHandlers().Replace(cleaned, string.Empty);
        return ScriptUrls().Replace(cleaned, "$1=\"#\"");
    }
}
