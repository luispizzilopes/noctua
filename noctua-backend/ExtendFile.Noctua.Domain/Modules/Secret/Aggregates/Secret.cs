using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Secret.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Secret.Aggregates;

/// <summary>
/// Segredo do cofre local, referenciado por nome nas instruções (<c>{segredos.NOME}</c>).
/// O agregado só conhece o valor já cifrado: o texto puro nunca passa por ele (RN-P10).
/// </summary>
public class Secret : AggregateRoot<Guid>
{
    public const int NameMaxLength = 64;
    public const int DescriptionMaxLength = 500;

    // \z (e não $): "$" aceitaria um \n no fim do nome.
    private static readonly Regex NamePattern = new(@"^[A-Z][A-Z0-9_]*\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string EncryptedValue { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private Secret() { }

    public static bool IsValidName(string? name)
        => name is { Length: > 0 and <= NameMaxLength } && NamePattern.IsMatch(name);

    public static ErrorOr<Secret> Create(string name, string encryptedValue, string? description, DateTime nowUtc)
    {
        var errors = new List<Error>();

        if (!IsValidName(name))
            errors.Add(SecretErrors.NameInvalid);
        if (string.IsNullOrEmpty(encryptedValue))
            errors.Add(SecretErrors.ValueEmpty);

        var trimmedDescription = NormalizeDescription(description);
        if (trimmedDescription is { Length: > DescriptionMaxLength })
            errors.Add(SecretErrors.DescriptionInvalid);

        if (errors.Count > 0)
            return errors;

        return new Secret
        {
            Id = Guid.NewGuid(),
            Name = name,
            EncryptedValue = encryptedValue,
            Description = trimmedDescription,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
    }

    public ErrorOr<Success> ReplaceValue(string encryptedValue, DateTime nowUtc)
    {
        if (string.IsNullOrEmpty(encryptedValue))
            return SecretErrors.ValueEmpty;

        EncryptedValue = encryptedValue;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    public ErrorOr<Success> ChangeDescription(string? description, DateTime nowUtc)
    {
        var trimmed = NormalizeDescription(description);
        if (trimmed is { Length: > DescriptionMaxLength })
            return SecretErrors.DescriptionInvalid;

        Description = trimmed;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    private static string? NormalizeDescription(string? description)
        => string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
