using ExtendFile.Noctua.Presentation.Hubs;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace ExtendFile.Noctua.Tests.Support;

public static class HubClient
{
    /// <summary>Conexão ao hub pelo TestServer (long polling), com o token na query como o navegador faz.</summary>
    public static HubConnection Build(NoctuaWebApplicationFactory factory, string? token)
    {
        var server = factory.Server;

        return new HubConnectionBuilder()
            .WithUrl(new Uri(NoctuaWebApplicationFactory.BaseUrl + NoctuaHub.Route), options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                if (token is not null)
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
    }
}
