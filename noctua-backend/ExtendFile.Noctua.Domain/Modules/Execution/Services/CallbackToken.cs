using System.Security.Cryptography;
using System.Text;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// O token de callback e o hash que vai para o banco (RN-H30). O token é derivado de um identificador (o da espera) com a chave
/// local: as novas tentativas da requisição inicial recriam o <b>mesmo</b> texto sem que ele seja guardado, e outra espera tem outro.
/// </summary>
public static class CallbackToken
{
    /// <summary>base64url de 32 bytes (HMAC-SHA256), 43 caracteres.</summary>
    public static string Derive(byte[] key, Guid id)
    {
        var mac = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(id.ToString("N")));
        return Convert.ToBase64String(mac).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>SHA-256 hexadecimal do token: é o que a espera guarda e o que a busca compara (RN-H36).</summary>
    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
