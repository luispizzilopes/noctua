using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Uma entrada da allowlist: host e, opcionalmente, a porta. Sem porta vale para qualquer uma.</summary>
public sealed record AllowedHost(string Host, int? Port)
{
    public override string ToString() => Port is { } port ? $"{Host}:{port}" : Host;
}

/// <summary>Regras puras de destino (RN-H10, RN-H11): quais endereços são de rede interna e como casa a allowlist.</summary>
public static partial class DestinationRules
{
    [GeneratedRegex(@"^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?)(?:\.[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?)*$", RegexOptions.CultureInvariant)]
    private static partial Regex HostPattern();

    /// <summary>Loopback, privados, link-local (inclusive metadados de nuvem), CGNAT, <c>0.0.0.0</c>, multicast e reservados.
    /// O IPv4 mapeado em IPv6 (<c>::ffff:a.b.c.d</c>) é normalizado antes de comparar.</summary>
    public static bool IsInternal(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (IPAddress.IsLoopback(address))
            return true;

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 0                                       // 0.0.0.0/8
                   || b[0] == 10                                   // 10/8
                   || (b[0] == 100 && b[1] is >= 64 and <= 127)    // CGNAT 100.64/10
                   || (b[0] == 169 && b[1] == 254)                 // link-local e metadados de nuvem
                   || (b[0] == 172 && b[1] is >= 16 and <= 31)     // 172.16/12
                   || (b[0] == 192 && b[1] == 168)                 // 192.168/16
                   || b[0] >= 224;                                 // multicast, reservado e broadcast
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = address.GetAddressBytes();
            return address.Equals(IPAddress.IPv6None) || address.Equals(IPAddress.IPv6Any)
                   || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast
                   || (b[0] & 0xFE) == 0xFC;                       // fc00::/7
        }

        return true;
    }

    /// <summary>Casa o host da URL (e a porta efetiva) com a allowlist; comparação sem diferenciar caixa.</summary>
    public static bool IsAllowed(IEnumerable<AllowedHost> allowlist, string host, int port)
    {
        host = NormalizeHost(host);
        return allowlist.Any(entry => string.Equals(entry.Host, host, StringComparison.OrdinalIgnoreCase)
                                      && (entry.Port is null || entry.Port == port));
    }

    /// <summary>Aceita só host (e porta opcional): sem esquema, caminho, usuário ou curinga (RN-H11).</summary>
    public static (AllowedHost? Entry, string? Error) ParseAllowedHost(string? input)
    {
        const string format = "Informe só o host e, se quiser, a porta (ex.: localhost:3000), sem esquema nem caminho.";
        var text = input?.Trim() ?? string.Empty;
        if (text.Length == 0)
            return (null, "Informe um host.");

        if (text.Contains("://") || text.Contains('/') || text.Contains('?') || text.Contains('#') || text.Contains('@')
            || text.Contains('*') || text.Contains(' '))
            return (null, format);

        string host;
        string? portText = null;

        if (text.StartsWith('['))
        {
            var close = text.IndexOf(']');
            if (close < 0)
                return (null, format);

            host = text[1..close];
            var rest = text[(close + 1)..];
            if (rest.Length > 0)
            {
                if (!rest.StartsWith(':'))
                    return (null, format);
                portText = rest[1..];
            }

            if (!IPAddress.TryParse(host, out var v6) || v6.AddressFamily != AddressFamily.InterNetworkV6)
                return (null, format);
        }
        else
        {
            var colon = text.LastIndexOf(':');
            if (colon >= 0)
            {
                host = text[..colon];
                portText = text[(colon + 1)..];
            }
            else
            {
                host = text;
            }

            if (!IPAddress.TryParse(host, out _) && !HostPattern().IsMatch(host.ToLowerInvariant()))
                return (null, format);
        }

        int? port = null;
        if (portText is not null)
        {
            if (!int.TryParse(portText, out var parsed) || parsed is < 1 or > 65535)
                return (null, "A porta deve estar entre 1 e 65535.");
            port = parsed;
        }

        return (new AllowedHost(NormalizeHost(host), port), null);
    }

    public static string NormalizeHost(string host)
        => host.Trim('[', ']').TrimEnd('.').ToLowerInvariant();
}
