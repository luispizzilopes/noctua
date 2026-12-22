using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Presentation.Callbacks;

/// <summary>O endereço local da instância (<c>http://127.0.0.1:porta</c>), base de <c>{callback.url}</c> quando não há URL pública (RN-H37).</summary>
public sealed class LocalEndpoint : ILocalEndpoint
{
    public LocalEndpoint(int port)
    {
        BaseUrl = $"http://127.0.0.1:{port}";
    }

    public string BaseUrl { get; }
}
