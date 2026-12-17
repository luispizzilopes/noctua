using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Domain.Modules.Email.Services;

public static partial class EmailAddress
{
    public const int MaxLength = 254;

    // Conferência simples e de propósito: o servidor é quem decide se o endereço existe.
    [GeneratedRegex(@"^[^\s@<>,;""]+@[^\s@<>,;""]+\.[^\s@<>,;""]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static bool IsValid(string? address)
        => address is { Length: > 0 and <= MaxLength } && Pattern().IsMatch(address);
}
