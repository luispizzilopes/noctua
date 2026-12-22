using System.Net;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Infrastructure.Services.Http;

/// <summary>
/// Política de destino das etapas HTTP (RN-H10, RN-H11): só <c>http</c>/<c>https</c> e nada de rede interna, a menos que o host
/// (e a porta) esteja na allowlist da instância. A allowlist vem das configurações em cache; singleton porque a conexão do
/// <c>HttpClient</c> o consulta fora de qualquer escopo de requisição.
/// </summary>
public sealed class DestinationGuard : IDestinationGuard
{
    private readonly IServiceScopeFactory _scopes;

    public DestinationGuard(IServiceScopeFactory scopes)
    {
        _scopes = scopes;
    }

    public async Task<DestinationVerdict> CheckUriAsync(Uri uri, CancellationToken cancellationToken = default)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme is not ("http" or "https"))
            return DestinationVerdict.Deny("Só os esquemas http e https são aceitos.");

        // IP escrito na URL: dá para decidir antes de conectar, com a mesma regra da conexão.
        if (IPAddress.TryParse(uri.Host.Trim('[', ']'), out var literal))
            return await CheckAddressAsync(uri.Host, uri.Port, literal, cancellationToken);

        return DestinationVerdict.Allow;
    }

    public async Task<DestinationVerdict> CheckAddressAsync(string host, int port, IPAddress address, CancellationToken cancellationToken = default)
    {
        if (!DestinationRules.IsInternal(address))
            return DestinationVerdict.Allow;

        var allowlist = await ReadAllowlistAsync(cancellationToken);
        return DestinationRules.IsAllowed(allowlist, host, port)
            ? DestinationVerdict.Allow
            : DestinationVerdict.Deny(
                $"O destino {DestinationRules.NormalizeHost(host)}:{port} é de rede interna e não é permitido. "
                + $"Para liberar, adicione \"{DestinationRules.NormalizeHost(host)}:{port}\" na lista de hosts permitidos, em Configurações.");
    }

    private async Task<IReadOnlyList<AllowedHost>> ReadAllowlistAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var settings = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>()
            .InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);

        return settings.HttpHosts
            .Select(h => DestinationRules.ParseAllowedHost(h).Entry)
            .OfType<AllowedHost>()
            .ToList();
    }
}
