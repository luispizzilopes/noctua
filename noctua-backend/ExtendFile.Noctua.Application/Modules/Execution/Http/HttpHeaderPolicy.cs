using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Http;

/// <summary>Quais headers têm o valor escondido em log e histórico, mesmo digitado à mão (RN-H12).</summary>
public static class HttpHeaderPolicy
{
    private static readonly HashSet<string> Fixed = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization", "Proxy-Authorization", "Cookie", "Set-Cookie", "X-Api-Key"
    };

    private static readonly string[] Fragments = ["token", "secret", "key"];

    public static bool IsSensitive(string name)
        => Fixed.Contains(name) || Fragments.Any(f => name.Contains(f, StringComparison.OrdinalIgnoreCase));

    /// <summary>O valor para exibir: "••••" nos sensíveis (mantendo o esquema quando o valor já veio mascarado, como <c>Bearer ••••</c>).</summary>
    public static string Display(string name, string value)
        => !IsSensitive(name) ? value
            : value.Contains(ISecretMasker.Replacement, StringComparison.Ordinal) ? value
            : ISecretMasker.Replacement;

    public static IReadOnlyList<HttpPair> Display(IEnumerable<HttpPair> headers)
        => headers.Select(h => new HttpPair(h.Name, Display(h.Name, h.Value))).ToList();
}
