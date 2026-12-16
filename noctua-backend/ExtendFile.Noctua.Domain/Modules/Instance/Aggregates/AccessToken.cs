using System.Security.Cryptography;
using System.Text;
using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Instance.Constants;
using ExtendFile.Noctua.Domain.Modules.Instance.Events;

namespace ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;

/// <summary>
/// Token de acesso local (<c>nct_...</c>). Só o hash SHA-256 é guardado: o valor completo
/// existe apenas na resposta que o gerou.
/// </summary>
public class AccessToken : AggregateRoot<Guid>
{
    public const string Prefix = "nct_";
    public const int HashLength = 64;

    public string TokenHash { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }

    public bool IsActive => RevokedAtUtc is null;

    private AccessToken() { }

    public static ErrorOr<AccessToken> Issue(string tokenHash, DateTime nowUtc)
    {
        if (!IsValidHash(tokenHash))
            return AccessTokenErrors.InvalidHash;

        return new AccessToken
        {
            Id = Guid.NewGuid(),
            TokenHash = tokenHash.ToLowerInvariant(),
            CreatedAtUtc = nowUtc
        };
    }

    public ErrorOr<Success> Revoke(DateTime nowUtc)
    {
        if (!IsActive)
            return AccessTokenErrors.AlreadyRevoked;

        RevokedAtUtc = nowUtc;
        AddEvent(new AccessTokenRevoked(Id));
        return Result.Success;
    }

    /// <summary>Compara o hash do token apresentado com o guardado, em tempo constante.</summary>
    public bool Matches(string candidateHash)
    {
        if (!IsActive || !IsValidHash(candidateHash))
            return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(TokenHash),
            Encoding.ASCII.GetBytes(candidateHash.ToLowerInvariant()));
    }

    /// <summary>Filtro barato antes de calcular o hash: descarta o que nem tem o formato de token.</summary>
    public static bool LooksLikeToken(string? raw)
        => raw is { Length: > 8 and <= 200 } && raw.StartsWith(Prefix, StringComparison.Ordinal);

    private static bool IsValidHash(string? hash)
        => hash is { Length: HashLength } && hash.All(Uri.IsHexDigit);
}
