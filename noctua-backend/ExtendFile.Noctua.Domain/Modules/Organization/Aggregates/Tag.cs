using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;

/// <summary>Etiqueta com identidade (RN-A04, RN-A19, RN-A20): nome sem diferenciar caixa, cor opcional.</summary>
public partial class Tag : AggregateRoot<Guid>
{
    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();

    public string Name { get; private set; } = string.Empty;
    public string NormalizedName { get; private set; } = string.Empty;
    public string? Color { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private Tag() { }

    public static Tag Create(TagName name, DateTime nowUtc) => new()
    {
        Id = Guid.NewGuid(),
        Name = name.Value,
        NormalizedName = name.Normalized,
        CreatedAtUtc = nowUtc
    };

    /// <summary>Renomeia. Outra etiqueta equivalente já existindo é problema de quem chama (precisa mesclar).</summary>
    public void Rename(TagName name)
    {
        Name = name.Value;
        NormalizedName = name.Normalized;
    }

    public ErrorOr<Success> SetColor(string? color)
    {
        if (string.IsNullOrWhiteSpace(color))
        {
            Color = null;
            return Result.Success;
        }

        var trimmed = color.Trim();
        if (!ColorPattern().IsMatch(trimmed))
            return OrganizationErrors.TagColorInvalid;

        Color = trimmed.ToUpperInvariant();
        return Result.Success;
    }
}
