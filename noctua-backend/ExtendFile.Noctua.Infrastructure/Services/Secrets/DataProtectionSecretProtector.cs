using System.Security.Cryptography;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using Microsoft.AspNetCore.DataProtection;

namespace ExtendFile.Noctua.Infrastructure.Services.Secrets;

/// <summary>
/// Cifra com o ASP.NET Data Protection. As chaves ficam em <c>~/.noctua/keys</c>, fora do banco:
/// copiar só o <c>noctua.db</c> para outra máquina não revela nenhum segredo.
/// </summary>
public class DataProtectionSecretProtector : ISecretProtector
{
    /// <summary>Propósito fixo: troque o sufixo de versão se o formato guardado mudar um dia.</summary>
    public const string Purpose = "Noctua.Secrets.v1";

    private readonly IDataProtector _protector;

    public DataProtectionSecretProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector(Purpose);
    }

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public bool TryUnprotect(string protectedValue, out string plaintext)
    {
        try
        {
            plaintext = _protector.Unprotect(protectedValue);
            return true;
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            plaintext = string.Empty;
            return false;
        }
    }
}
