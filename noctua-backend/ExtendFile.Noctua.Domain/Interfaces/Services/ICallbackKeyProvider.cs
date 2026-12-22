namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// A chave local de 32 bytes de que os tokens de callback são derivados (RN-H30). Fica em <c>keys/</c>, fora do banco, e é criada
/// na primeira vez que alguém a pede. Copiar só o banco não reproduz os tokens.
/// </summary>
public interface ICallbackKeyProvider
{
    byte[] GetKey();
}
