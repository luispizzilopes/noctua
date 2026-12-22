using System.Net;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <param name="Reason">Em português, citando o host e onde liberar; vazio quando permitido.</param>
public sealed record DestinationVerdict(bool Allowed, string Reason = "")
{
    public static DestinationVerdict Allow { get; } = new(true);
    public static DestinationVerdict Deny(string reason) => new(false, reason);
}

/// <summary>
/// Decide se uma requisição pode ir a um destino (RN-H10, RN-H11): só <c>http</c> e <c>https</c>, e nada de rede interna
/// fora da allowlist da instância. A checagem de endereço vale para o IP resolvido de cada conexão, inclusive nos redirects.
/// Compartilhado pela etapa HTTP, pela prévia e pelas etapas de polling e callback.
/// </summary>
public interface IDestinationGuard
{
    /// <summary>Esquema e host da URL (antes de conectar).</summary>
    Task<DestinationVerdict> CheckUriAsync(Uri uri, CancellationToken cancellationToken = default);

    /// <summary>Um endereço já resolvido para <paramref name="host"/>:<paramref name="port"/>: o que decide a conexão.</summary>
    Task<DestinationVerdict> CheckAddressAsync(string host, int port, IPAddress address, CancellationToken cancellationToken = default);
}
