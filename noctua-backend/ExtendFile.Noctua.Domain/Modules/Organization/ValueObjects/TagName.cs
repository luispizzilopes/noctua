using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;

/// <summary>
/// Nome de etiqueta (RN-A19). Único ponto de normalização, reaproveitado por comandos, importação e filtros: espaços
/// nas pontas saem e a comparação ignora maiúsculas e minúsculas. A grafia digitada primeiro é a exibida.
/// </summary>
public sealed record TagName
{
    public const int MaxLength = 30;

    public string Value { get; }
    public string Normalized { get; }

    private TagName(string value)
    {
        Value = value;
        Normalized = Normalize(value);
    }

    public static ErrorOr<TagName> Create(string? raw)
    {
        var value = raw?.Trim() ?? string.Empty;
        return value.Length is 0 or > MaxLength ? OrganizationErrors.TagNameInvalid : new TagName(value);
    }

    /// <summary>Forma usada para comparar e filtrar; vazio quando o texto não tem conteúdo.</summary>
    public static string Normalize(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant();
}
