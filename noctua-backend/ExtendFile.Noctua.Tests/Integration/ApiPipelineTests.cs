using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceHealth;
using ExtendFile.Noctua.Tests.Support;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class ApiPipelineTests : IClassFixture<NoctuaWebApplicationFactory>, IAsyncLifetime
{
    private readonly NoctuaWebApplicationFactory _factory;
    private HttpClient _client = null!;

    public ApiPipelineTests(NoctuaWebApplicationFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync() => _client = await _factory.CreateAuthenticatedClientAsync();

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Health_goes_through_full_pipeline_and_returns_utc_iso_date()
    {
        var response = await _client.GetAsync("/api/v1/instance/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("ok", json.RootElement.GetProperty("status").GetString());
        Assert.EndsWith("Z", json.RootElement.GetProperty("serverTimeUtc").GetString());
    }

    [Fact]
    public async Task Example_query_is_resolved_by_container()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var result = await mediator.Send(new GetInstanceHealthQuery());

        Assert.False(result.IsError);
    }

    [Fact]
    public async Task Invalid_command_returns_400_with_every_field_and_does_not_run_handler()
    {
        var before = TestCreateCommandHandler.Calls;

        var response = await _client.PostAsJsonAsync("/api/v1/test/validate", new { name = "", priority = 9 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        Assert.Equal("O nome é obrigatório.", errors.GetProperty("request.name")[0].GetString());
        Assert.Equal("A prioridade deve estar entre 1 e 3.", errors.GetProperty("request.priority")[0].GetString());
        Assert.Equal(before, TestCreateCommandHandler.Calls);
    }

    [Theory]
    [InlineData("not-found", HttpStatusCode.NotFound, "Automation.NotFound", "Automação não encontrada.")]
    [InlineData("conflict", HttpStatusCode.Conflict, "Automation.NameInUse", "Já existe uma automação com esse nome.")]
    public async Task Business_errors_become_problem_details(string kind, HttpStatusCode status, string code, string detail)
    {
        var response = await _client.GetAsync($"/api/v1/test/error/{kind}");

        Assert.Equal(status, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.Equal(detail, json.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Unexpected_exception_returns_generic_500_without_internal_details()
    {
        var response = await _client.GetAsync("/api/v1/test/error/boom");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("segredo interno", body);
        Assert.DoesNotContain("InvalidOperationException", body);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("InternalServerError", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Request_body_above_the_limit_is_413_and_a_malformed_one_is_400_never_500()
    {
        var tooLarge = await _client.GetAsync("/api/v1/test/error/too-large");
        var malformed = await _client.GetAsync("/api/v1/test/error/malformed");

        await tooLarge.AssertProblemAsync(HttpStatusCode.RequestEntityTooLarge, "RequestEntityTooLarge");
        await malformed.AssertProblemAsync(HttpStatusCode.BadRequest, "RequestRejected");
        Assert.DoesNotContain("Request body too large", await tooLarge.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Unknown_api_route_returns_404_problem_instead_of_spa()
    {
        var response = await _client.GetAsync("/api/v1/nao-existe");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Route.NotFound", json.RootElement.GetProperty("code").GetString());
    }
}
