namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>O endereço local da própria instância (<c>http://127.0.0.1:porta</c>): a base de <c>{callback.url}</c> quando não há URL pública (RN-H37).</summary>
public interface ILocalEndpoint
{
    string BaseUrl { get; }
}
