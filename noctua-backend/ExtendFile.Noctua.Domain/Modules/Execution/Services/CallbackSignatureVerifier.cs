using System.Security.Cryptography;
using System.Text;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// Confere o remetente do callback (RN-H35): o segredo compartilhado no header ou a assinatura HMAC-SHA256 do corpo bruto em
/// hexadecimal (prefixo <c>sha256=</c> opcional). Compara em tempo constante. Puro: o segredo chega já lido do cofre.
/// </summary>
public static class CallbackSignatureVerifier
{
    private const string Prefix = "sha256=";

    /// <param name="headerValue">O valor do header configurado; ausente = não confere.</param>
    public static bool Verify(CallbackSender sender, string? headerValue, ReadOnlySpan<byte> rawBody, string secret)
    {
        if (string.IsNullOrEmpty(headerValue) || string.IsNullOrEmpty(secret))
            return false;

        return sender.Kind switch
        {
            CallbackSenderKind.SharedSecret => SameText(headerValue.Trim(), secret),
            CallbackSenderKind.HmacSha256 => SameSignature(headerValue.Trim(), rawBody, secret),
            _ => false
        };
    }

    private static bool SameSignature(string received, ReadOnlySpan<byte> body, string secret)
    {
        var hex = received.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? received[Prefix.Length..] : received;

        byte[] given;
        try
        {
            given = Convert.FromHexString(hex);
        }
        catch (FormatException)
        {
            return false;
        }

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        return CryptographicOperations.FixedTimeEquals(given, expected);
    }

    /// <summary>Compara os dois textos por hash para o tempo não depender de onde eles divergem nem do tamanho.</summary>
    private static bool SameText(string a, string b)
        => CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}
