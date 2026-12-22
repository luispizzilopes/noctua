using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using ExtendFile.Noctua.Presentation.Filters;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// A exceção ao token Bearer é a superfície mais sensível da API (RN-H36, ADR-14): este teste lista as rotas anônimas e falha com
/// qualquer uma além da configuração inicial, da sessão, do estado público e do callback. Quem adicionar outra rota anônima precisa
/// mudar esta lista de propósito, e justificar no ADR.
/// </summary>
public class AnonymousRoutesArchitectureTests : IDisposable
{
    private readonly NoctuaWebApplicationFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static readonly string[] Expected =
    [
        "GET api/v{version:apiVersion}/instance/status/public",
        "POST api/v{version:apiVersion}/instance/session",
        "POST api/v{version:apiVersion}/instance/setup",
        "* api/v{version:apiVersion}/callbacks/{token}"
    ];

    /// <summary>As rotas que respondem sem o token Bearer: marcadas com <c>[AllowAnonymous]</c> (a rota de callback aceita todos os métodos e responde a rejeição genérica a quase todos).</summary>
    public static IReadOnlyList<string> AnonymousRoutes(IEnumerable<Endpoint> endpoints)
        => endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .SelectMany(e =>
            {
                var methods = e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
                var route = e.RoutePattern.RawText ?? string.Empty;
                // O callback aceita muitos métodos e sempre rejeita o que não é POST/PUT; conta como uma rota só.
                var verbs = e.Metadata.GetMetadata<PublicCallbackEndpointAttribute>() is not null ? ["*"] : methods?.ToArray() ?? ["*"];
                return verbs.Select(verb => $"{verb} {route}");
            })
            .Distinct()
            .Order()
            .ToList();

    [Fact]
    public void Only_the_initial_setup_the_session_the_public_status_and_the_callback_are_anonymous()
    {
        var endpoints = _factory.Services.GetServices<EndpointDataSource>().SelectMany(d => d.Endpoints).ToList();

        var anonymous = AnonymousRoutes(endpoints);

        Assert.Equal(Expected.Order(), anonymous);
    }

    [Fact]
    public void The_callback_route_is_the_only_one_marked_as_public_callback()
    {
        var endpoints = _factory.Services.GetServices<EndpointDataSource>().SelectMany(d => d.Endpoints).OfType<RouteEndpoint>().ToList();

        var marked = endpoints.Where(e => e.Metadata.GetMetadata<PublicCallbackEndpointAttribute>() is not null).ToList();

        var route = Assert.Single(marked);
        Assert.Equal("api/v{version:apiVersion}/callbacks/{token}", route.RoutePattern.RawText);
    }

    [Fact]
    public void An_extra_anonymous_route_is_detected_by_the_check()
    {
        var extra = new RouteEndpoint(
            _ => Task.CompletedTask, RoutePatternFactory.Parse("api/v1/qualquer-coisa"), 0,
            new EndpointMetadataCollection(new AllowAnonymousAttribute(), new HttpMethodMetadata(["GET"])), "extra");
        var endpoints = _factory.Services.GetServices<EndpointDataSource>().SelectMany(d => d.Endpoints).Append(extra).ToList();

        var anonymous = AnonymousRoutes(endpoints);

        Assert.NotEqual(Expected.Order(), anonymous);
        Assert.Contains("GET api/v1/qualquer-coisa", anonymous);
    }

    [Fact]
    public void No_endpoint_other_than_the_callback_depends_on_the_public_host()
    {
        // O guarda de Host aceita o Host público só em endpoints com a marca; nenhum outro a tem.
        var all = _factory.Services.GetServices<EndpointDataSource>().SelectMany(d => d.Endpoints).OfType<RouteEndpoint>().ToList();

        Assert.Equal(1, all.Count(e => e.Metadata.GetMetadata<PublicCallbackEndpointAttribute>() is not null));
        Assert.All(all.Where(e => e.RoutePattern.RawText?.StartsWith("hubs") == true),
            e => Assert.Null(e.Metadata.GetMetadata<PublicCallbackEndpointAttribute>()));
    }
}
