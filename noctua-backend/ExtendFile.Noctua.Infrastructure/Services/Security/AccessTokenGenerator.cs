using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Instance.Aggregates;

namespace ExtendFile.Noctua.Infrastructure.Services.Security;

public class AccessTokenGenerator : IAccessTokenGenerator
{
    public const int TokenBytes = 32;

    public GeneratedAccessToken Generate()
    {
        var random = RandomNumberGenerator.GetBytes(TokenBytes);
        var token = AccessToken.Prefix + Base64Url.EncodeToString(random);
        return new GeneratedAccessToken(token, Hash(token));
    }

    public string Hash(string token)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
