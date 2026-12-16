using SecretAggregate = ExtendFile.Noctua.Domain.Modules.Secret.Aggregates.Secret;

namespace ExtendFile.Noctua.Application.Modules.Secret.Responses;

/// <summary>Nunca carrega o valor, nem cifrado (RN-P10).</summary>
/// <param name="Readable">Falso quando o valor guardado não pode ser decifrado com as chaves desta máquina.</param>
public record SecretResponse(
    string Name,
    string? Description,
    bool Readable,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static SecretResponse From(SecretAggregate secret, bool readable) => new(
        secret.Name,
        secret.Description,
        readable,
        secret.CreatedAtUtc,
        secret.UpdatedAtUtc);
}
