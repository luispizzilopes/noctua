namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Cifra e decifra os valores do cofre com chaves que ficam fora do banco.</summary>
public interface ISecretProtector
{
    string Protect(string plaintext);

    /// <summary>Falha de decifragem (chaves de outra máquina, dado corrompido) não é exceção: devolve <c>false</c>.</summary>
    bool TryUnprotect(string protectedValue, out string plaintext);
}
