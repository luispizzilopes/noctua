using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class ModelProfileApiTests : IDisposable
{
    private const string Url = "/api/v1/model-profiles";

    private readonly TempDirectory _temp = new();
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        _temp.Dispose();
    }

    private NoctuaWebApplicationFactory NewFactory(Action<IServiceCollection>? configure = null)
    {
        var factory = new NoctuaWebApplicationFactory { ConfigureServices = configure };
        _disposables.Add(factory);
        return factory;
    }

    private static object Body(
        string name, string model, string? provider = null, string? effort = null, int? maxTurns = null, string? fallbackModel = null)
        => new { name, model, provider, effort, maxTurns, fallbackModel };

    private static async Task<JsonDocument> CreateOkAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync(Url, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task<JsonElement[]> ListAsync(HttpClient client)
    {
        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("items").EnumerateArray().Select(e => e.Clone()).ToArray();
    }

    private static Guid IdOf(JsonElement[] items, string name)
        => items.Single(i => i.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();

    // ---------- perfis iniciais e padrão

    [Fact]
    public async Task Fresh_instance_has_the_three_initial_profiles_with_Equilibrado_as_the_only_default()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var items = await ListAsync(client);

        Assert.Equal(["Equilibrado", "Profundo", "Rápido"], items.Select(i => i.GetProperty("name").GetString()!).ToArray());
        var defaults = items.Where(i => i.GetProperty("isDefault").GetBoolean()).ToArray();
        Assert.Equal("Equilibrado", Assert.Single(defaults).GetProperty("name").GetString());

        var deep = items.Single(i => i.GetProperty("name").GetString() == "Profundo");
        Assert.Equal("opus", deep.GetProperty("model").GetString());
        Assert.Equal("sonnet", deep.GetProperty("fallbackModel").GetString());
        Assert.Equal("High", deep.GetProperty("effort").GetString());
        Assert.Equal(60, deep.GetProperty("maxTurns").GetInt32());
        Assert.Equal("anthropic", deep.GetProperty("provider").GetString());
    }

    [Fact]
    public async Task Setting_another_profile_as_default_leaves_it_as_the_only_one()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var fastId = IdOf(await ListAsync(client), "Rápido");

        var response = await client.PutAsync($"{Url}/{fastId}/default", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.True(json.RootElement.GetProperty("isDefault").GetBoolean());
        var defaults = (await ListAsync(client)).Where(i => i.GetProperty("isDefault").GetBoolean()).ToArray();
        Assert.Equal("Rápido", Assert.Single(defaults).GetProperty("name").GetString());
    }

    [Fact]
    public async Task Setting_an_unknown_profile_as_default_is_404_and_keeps_the_current_one()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PutAsync($"{Url}/{Guid.NewGuid()}/default", null);

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "ModelProfile.NotFound");
        Assert.Equal("Equilibrado", Assert.Single(await ListAsync(client), i => i.GetProperty("isDefault").GetBoolean())
            .GetProperty("name").GetString());
    }

    [Fact]
    public async Task Setup_run_again_after_a_token_reset_does_not_recreate_deleted_profiles()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var fastId = IdOf(await ListAsync(client), "Rápido");
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Url}/{fastId}")).StatusCode);

        using var scope = factory.Services.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<MediatR.IMediator>();
        await mediator.Send(new ExtendFile.Noctua.Application.Modules.Instance.Commands.ResetAccessToken.ResetAccessTokenCommand());
        using var anonymous = factory.CreateClient();
        var setup = await anonymous.PostAsync("/api/v1/instance/setup", null);
        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        using var again = await factory.CreateAuthenticatedClientAsync(await setup.ReadTokenAsync());

        Assert.Equal(["Equilibrado", "Profundo"], (await ListAsync(again)).Select(i => i.GetProperty("name").GetString()!).ToArray());
    }

    // ---------- cadastro

    [Fact]
    public async Task Valid_profile_is_created_and_listed_and_is_not_the_default()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        using var created = await CreateOkAsync(client, Body("Pesado", "opus", effort: "High", maxTurns: 80, fallbackModel: "sonnet"));

        var root = created.RootElement;
        Assert.NotEqual(Guid.Empty, root.GetProperty("id").GetGuid());
        Assert.Equal("Pesado", root.GetProperty("name").GetString());
        Assert.Equal("anthropic", root.GetProperty("provider").GetString());
        Assert.Equal(80, root.GetProperty("maxTurns").GetInt32());
        Assert.False(root.GetProperty("isDefault").GetBoolean());
        Assert.Contains("Pesado", (await ListAsync(client)).Select(i => i.GetProperty("name").GetString()));

        var detail = await client.GetAsync($"{Url}/{root.GetProperty("id").GetGuid()}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
    }

    [Fact]
    public async Task Omitted_turns_default_to_30()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        using var created = await CreateOkAsync(client, Body("Simples", "sonnet"));

        Assert.Equal(30, created.RootElement.GetProperty("maxTurns").GetInt32());
    }

    [Fact]
    public async Task Fallback_equal_to_the_primary_model_is_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Igual", "opus", fallbackModel: "opus"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty("ModelProfile.FallbackModel.SameAsModel", out _));
    }

    [Fact]
    public async Task Provider_other_than_anthropic_is_400_saying_only_anthropic_is_supported()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Outro", "gpt-5", provider: "openai"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Anthropic", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task Turns_outside_the_range_are_400(int turns)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("Turnos", "opus", maxTurns: turns));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Duplicate_name_ignoring_case_is_409_on_create_and_on_update()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var mine = await CreateOkAsync(client, Body("Meu", "opus"));
        var id = mine.RootElement.GetProperty("id").GetGuid();

        var create = await client.PostAsJsonAsync(Url, Body("equilibrado", "opus"));
        var update = await client.PutAsJsonAsync($"{Url}/{id}", Body("PROFUNDO", "opus"));
        var sameName = await client.PutAsJsonAsync($"{Url}/{id}", Body("meu", "sonnet"));

        await create.AssertProblemAsync(HttpStatusCode.Conflict, "ModelProfile.NameInUse");
        await update.AssertProblemAsync(HttpStatusCode.Conflict, "ModelProfile.NameInUse");
        Assert.Equal(HttpStatusCode.OK, sameName.StatusCode);
    }

    [Fact]
    public async Task Update_replaces_the_document_and_unknown_id_is_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var mine = await CreateOkAsync(client, Body("Meu", "opus", effort: "High", fallbackModel: "sonnet"));
        var id = mine.RootElement.GetProperty("id").GetGuid();

        var updated = await client.PutAsJsonAsync($"{Url}/{id}", Body("Meu", "haiku", maxTurns: 5));
        var missing = await client.PutAsJsonAsync($"{Url}/{Guid.NewGuid()}", Body("X", "opus"));

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        using var json = await updated.ReadJsonAsync();
        Assert.Equal("haiku", json.RootElement.GetProperty("model").GetString());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("fallbackModel").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("effort").ValueKind);
        Assert.Equal(5, json.RootElement.GetProperty("maxTurns").GetInt32());
        await missing.AssertProblemAsync(HttpStatusCode.NotFound, "ModelProfile.NotFound");
    }

    [Fact]
    public async Task Failed_update_does_not_change_the_stored_profile()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var mine = await CreateOkAsync(client, Body("Meu", "opus"));
        var id = mine.RootElement.GetProperty("id").GetGuid();

        var clash = await client.PutAsJsonAsync($"{Url}/{id}", Body("Rápido", "haiku"));

        await clash.AssertProblemAsync(HttpStatusCode.Conflict, "ModelProfile.NameInUse");
        using var stored = await (await client.GetAsync($"{Url}/{id}")).ReadJsonAsync();
        Assert.Equal("Meu", stored.RootElement.GetProperty("name").GetString());
        Assert.Equal("opus", stored.RootElement.GetProperty("model").GetString());
    }

    // ---------- exclusão

    [Fact]
    public async Task Unused_profile_is_deleted_and_then_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        using var mine = await CreateOkAsync(client, Body("Descartável", "opus"));
        var id = mine.RootElement.GetProperty("id").GetGuid();

        var deleted = await client.DeleteAsync($"{Url}/{id}");
        var again = await client.DeleteAsync($"{Url}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await again.AssertProblemAsync(HttpStatusCode.NotFound, "ModelProfile.NotFound");
    }

    [Fact]
    public async Task Deleting_the_default_profile_is_409_until_another_becomes_the_default()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var items = await ListAsync(client);
        var balancedId = IdOf(items, "Equilibrado");

        var refused = await client.DeleteAsync($"{Url}/{balancedId}");
        await client.PutAsync($"{Url}/{IdOf(items, "Rápido")}/default", null);
        var allowed = await client.DeleteAsync($"{Url}/{balancedId}");

        await refused.AssertProblemAsync(HttpStatusCode.Conflict, "ModelProfile.IsDefault");
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    [Fact]
    public async Task Profile_in_use_is_409_citing_the_automation_and_the_step()
    {
        using var factory = NewFactory(services => services.AddSingleton<IModelProfileUsageChecker>(
            new FakeModelProfileUsageChecker(new ModelProfileUsage("Novas features do Kerdos", "Implementar"))));
        using var client = await factory.CreateAuthenticatedClientAsync();
        var deepId = IdOf(await ListAsync(client), "Profundo");

        var response = await client.DeleteAsync($"{Url}/{deepId}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "ModelProfile.InUse");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Novas features do Kerdos", body);
        Assert.Contains("Implementar", body);
        Assert.Contains("Profundo", IdsToNames(await ListAsync(client)));
    }

    private static IEnumerable<string?> IdsToNames(JsonElement[] items) => items.Select(i => i.GetProperty("name").GetString());

    // ---------- modelos sugeridos

    [Fact]
    public async Task Suggested_models_come_from_the_installed_cli()
    {
        if (!FakeClaude.IsSupported) return;
        var fake = FakeClaude.Create(_temp);
        using var factory = NewFactory(services => services.AddSingleton(ClaudeTestKit.Settings(fake.ScriptPath, _ => null)));
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"{Url}/suggested-models");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.Equal(["fable", "opus", "sonnet"], json.RootElement.GetProperty("models").EnumerateArray().Select(e => e.GetString()!).ToArray());
    }

    [Fact]
    public async Task Suggested_models_are_empty_without_a_claude_cli()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"{Url}/suggested-models");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        Assert.Empty(json.RootElement.GetProperty("models").EnumerateArray());
    }

    [Fact]
    public async Task Every_route_requires_the_access_token()
    {
        using var factory = NewFactory();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Url}/suggested-models")).StatusCode);
    }
}
