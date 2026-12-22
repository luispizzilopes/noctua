using System.Security.Cryptography;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Settings;

namespace ExtendFile.Noctua.Infrastructure.Services.Secrets;

/// <summary>
/// A chave de 32 bytes de que os tokens de callback são derivados (RN-H30). Fica em <c>keys/callback.key</c>, cifrada como os segredos
/// (<see cref="ISecretProtector"/>, mesmas chaves do Data Protection) e criada na primeira vez que alguém a pede. Copiar só o banco
/// não reproduz os tokens; perder a pasta <c>keys/</c> deixa as esperas pendentes inalcançáveis, e elas expiram pelo prazo.
/// </summary>
public sealed class FileCallbackKeyProvider : ICallbackKeyProvider
{
    public const string FileName = "callback.key";
    private const int KeyLength = 32;

    private readonly NoctuaPaths _paths;
    private readonly ISecretProtector _protector;
    private readonly object _lock = new();
    private byte[]? _key;

    public FileCallbackKeyProvider(NoctuaPaths paths, ISecretProtector protector)
    {
        _paths = paths;
        _protector = protector;
    }

    public byte[] GetKey()
    {
        if (_key is not null)
            return _key;

        lock (_lock)
            return _key ??= LoadOrCreate();
    }

    private byte[] LoadOrCreate()
    {
        _paths.EnsureCreated();
        var path = Path.Combine(_paths.Keys, FileName);

        if (File.Exists(path))
        {
            if (TryRead(path) is { } existing)
                return existing;

            // Ilegível (pasta de chaves de outra máquina, arquivo corrompido): uma chave nova; as esperas pendentes expiram (RN-H44).
            File.Delete(path);
        }

        var key = RandomNumberGenerator.GetBytes(KeyLength);
        var content = _protector.Protect(Convert.ToBase64String(key));

        try
        {
            // CreateNew: se outro processo criou a chave no mesmo instante, vale a dele.
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var writer = new StreamWriter(stream);
            writer.Write(content);
        }
        catch (IOException) when (File.Exists(path))
        {
            return TryRead(path) ?? throw new InvalidOperationException("A chave de callback existe, mas não pôde ser lida.");
        }

        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        return key;
    }

    private byte[]? TryRead(string path)
    {
        try
        {
            var text = File.ReadAllText(path).Trim();
            if (!_protector.TryUnprotect(text, out var plain))
                return null;

            var bytes = Convert.FromBase64String(plain);
            return bytes.Length == KeyLength ? bytes : null;
        }
        catch (Exception ex) when (ex is IOException or FormatException)
        {
            return null;
        }
    }
}
