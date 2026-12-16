namespace ExtendFile.Noctua.Domain.Interfaces.Services;

public record GeneratedAccessToken(string Token, string Hash);

public interface IAccessTokenGenerator
{
    /// <summary>Gera um token novo (<c>nct_...</c>) e o hash que deve ser guardado.</summary>
    GeneratedAccessToken Generate();

    /// <summary>Hash SHA-256 (hexadecimal minúsculo) do token apresentado.</summary>
    string Hash(string token);
}
