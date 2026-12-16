using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Settings;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class SecretApiTests : IDisposable
{
    private const string Url = "/api/v1/secrets";
    private const string Plaintext = "ghp_ValorSuperSecreto_8x7Q2";

    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
    }

    private NoctuaWebApplicationFactory NewFactory(Action<IServiceCollection>? configure = null, TempDirectory? home = null)
    {
        var factory = home is null
            ? new NoctuaWebApplicationFactory { ConfigureServices = configure }
            : new NoctuaWebApplicationFactory(home) { ConfigureServices = configure };
        _disposables.Add(factory);
        return factory;
    }

    private static object Body(string name, string? value, string? description = null) => new { name, value, description };

    private static async Task<HttpResponseMessage> CreateAsync(HttpClient client, string name, string value = Plaintext, string? description = null)
        => await client.PostAsJsonAsync(Url, Body(name, value, description));

    private static async Task<string> ErrorOfAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.GetProperty("errors").GetProperty(field)[0].GetString()!;
    }

    private static async Task<string> ResolveAsync(NoctuaWebApplicationFactory factory, string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISecretResolver>().ResolveAsync([name]);
        Assert.False(result.IsError, string.Join("; ", result.ErrorsOrEmptyList.Select(e => e.Description)));
        return result.Value[name];
    }

    // ---------- cadastro

    [Fact]
    public async Task Create_stores_the_secret_encrypted_and_never_echoes_the_value()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await CreateAsync(client, "SHEETS_TOKEN", description: "Token da planilha de cotações");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Plaintext, body);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("SHEETS_TOKEN", json.RootElement.GetProperty("name").GetString());
        Assert.Equal("Token da planilha de cotações", json.RootElement.GetProperty("description").GetString());
        Assert.True(json.RootElement.GetProperty("readable").GetBoolean());
        Assert.EndsWith("Z", json.RootElement.GetProperty("createdAtUtc").GetString());
    }

    [Fact]
    public async Task The_database_never_holds_the_plaintext()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN");

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.Database.SqlQueryRaw<string>("SELECT EncryptedValue AS Value FROM Secrets").SingleAsync();
            Assert.NotEqual(Plaintext, stored);
            Assert.DoesNotContain(Plaintext, stored);
        }

        var needle = Encoding.UTF8.GetBytes(Plaintext);
        var paths = factory.Services.GetRequiredService<NoctuaPaths>();
        foreach (var file in Directory.GetFiles(paths.Root, "noctua.db*"))
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            Assert.True(memory.ToArray().AsSpan().IndexOf(needle) < 0, $"Texto puro em {Path.GetFileName(file)}");
        }
    }

    [Fact]
    public async Task The_decryption_keys_live_outside_the_database_in_the_keys_folder()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN");

        var paths = factory.Services.GetRequiredService<NoctuaPaths>();

        Assert.NotEmpty(Directory.GetFiles(paths.Keys, "key-*.xml"));
    }

    [Theory]
    [InlineData("meu token")]
    [InlineData("sheets_token")]
    [InlineData("Sheets_Token")]
    [InlineData("1TOKEN")]
    [InlineData("_TOKEN")]
    [InlineData("TOKEN-X")]
    [InlineData("TOKEN.X")]
    public async Task Names_outside_the_format_return_400_and_create_nothing(string name)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await CreateAsync(client, name);

        Assert.Contains("letra maiúscula", await ErrorOfAsync(response, "request.name"));
        using var list = await (await client.GetAsync(Url)).ReadJsonAsync();
        Assert.Equal(0, list.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Empty_value_returns_400(string? value)
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("SHEETS_TOKEN", value));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Overlong_value_and_description_return_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(Url, Body("SHEETS_TOKEN", new string('x', 10_001), new string('d', 501)));

        using var json = await response.ReadJsonAsync();
        var fields = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToHashSet();
        Assert.Contains("request.value", fields);
        Assert.Contains("request.description", fields);
    }

    [Fact]
    public async Task Repeated_name_returns_409_and_keeps_the_first_value()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN", "primeiro");

        var second = await CreateAsync(client, "SHEETS_TOKEN", "segundo");

        await second.AssertProblemAsync(HttpStatusCode.Conflict, "Secret.NameInUse");
        Assert.Equal("primeiro", await ResolveAsync(factory, "SHEETS_TOKEN"));
    }

    // ---------- valor nunca devolvido

    [Fact]
    public async Task No_endpoint_returns_a_value_not_even_encrypted()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN", description: "Planilha");
        await CreateAsync(client, "GITHUB_TOKEN", "outro-valor-secreto");

        var list = await (await client.GetAsync(Url)).Content.ReadAsStringAsync();
        var one = await (await client.GetAsync($"{Url}/SHEETS_TOKEN")).Content.ReadAsStringAsync();
        var update = await (await client.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { value = "valor-novo-123" })).Content.ReadAsStringAsync();

        foreach (var body in new[] { list, one, update })
        {
            Assert.DoesNotContain(Plaintext, body);
            Assert.DoesNotContain("outro-valor-secreto", body);
            Assert.DoesNotContain("valor-novo-123", body);
            Assert.DoesNotContain("CfDJ8", body);   // prefixo de todo payload do Data Protection
            Assert.DoesNotContain("encryptedValue", body, StringComparison.OrdinalIgnoreCase);
        }

        // E o formato é só: nome, descrição, legível e datas.
        using var json = JsonDocument.Parse(one);
        Assert.Equal(
            ["createdAtUtc", "description", "name", "readable", "updatedAtUtc"],
            json.RootElement.EnumerateObject().Select(p => p.Name).Order());
    }

    [Fact]
    public async Task List_is_paginated_and_ordered_by_name()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        foreach (var name in new[] { "C_TOKEN", "A_TOKEN", "B_TOKEN" })
            await CreateAsync(client, name, "v");

        using var second = await (await client.GetAsync($"{Url}?page=2&pageSize=2")).ReadJsonAsync();

        Assert.Equal(["C_TOKEN"], second.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        Assert.Equal(3, second.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Get_returns_404_for_an_unknown_secret()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"{Url}/NAO_EXISTE");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "Secret.NotFound");
    }

    // ---------- atualização

    [Fact]
    public async Task Replacing_the_value_makes_the_next_resolution_use_it()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN", "antigo");
        Assert.Equal("antigo", await ResolveAsync(factory, "SHEETS_TOKEN"));

        var response = await client.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { value = "novo" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("novo", await ResolveAsync(factory, "SHEETS_TOKEN"));
    }

    [Fact]
    public async Task Changing_only_the_description_keeps_the_value_and_empty_clears_it()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN", "valor-original", "antiga");

        using var changed = await (await client.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { description = "nova" })).ReadJsonAsync();
        Assert.Equal("nova", changed.RootElement.GetProperty("description").GetString());
        Assert.Equal("valor-original", await ResolveAsync(factory, "SHEETS_TOKEN"));

        using var cleared = await (await client.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { description = "" })).ReadJsonAsync();
        Assert.Equal(JsonValueKind.Null, cleared.RootElement.GetProperty("description").ValueKind);
        Assert.Equal("valor-original", await ResolveAsync(factory, "SHEETS_TOKEN"));
    }

    [Fact]
    public async Task Update_with_nothing_to_change_or_an_empty_value_returns_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN", "valor");

        var nothing = await client.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { });
        var emptyValue = await client.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { value = "" });

        Assert.Equal(HttpStatusCode.BadRequest, nothing.StatusCode);
        Assert.Contains("Informe o novo valor", await ErrorOfAsync(nothing, "Secret.NothingToUpdate"));
        Assert.Equal(HttpStatusCode.BadRequest, emptyValue.StatusCode);
        Assert.Equal("valor", await ResolveAsync(factory, "SHEETS_TOKEN"));
    }

    [Fact]
    public async Task Update_of_an_unknown_secret_returns_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync($"{Url}/NAO_EXISTE", new { value = "x" });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "Secret.NotFound");
    }

    // ---------- exclusão

    [Fact]
    public async Task Delete_removes_the_secret()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN");

        var deleted = await client.DeleteAsync($"{Url}/SHEETS_TOKEN");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/SHEETS_TOKEN")).StatusCode);
        // O nome volta a poder ser usado.
        Assert.Equal(HttpStatusCode.OK, (await CreateAsync(client, "SHEETS_TOKEN", "de novo")).StatusCode);
    }

    [Fact]
    public async Task Delete_of_an_unknown_secret_returns_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"{Url}/NAO_EXISTE");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "Secret.NotFound");
    }

    [Fact]
    public async Task Delete_is_refused_with_409_naming_the_active_automations_that_reference_it()
    {
        using var factory = NewFactory(services => services.AddSingleton<ISecretUsageChecker>(
            new FakeSecretUsageChecker("Atualizar planilha de cotações")));
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN");

        var response = await client.DeleteAsync($"{Url}/SHEETS_TOKEN");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Secret.InUse");
        using var problem = await response.ReadJsonAsync();
        Assert.Contains("Atualizar planilha de cotações", problem.RootElement.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Url}/SHEETS_TOKEN")).StatusCode);
    }

    // ---------- referência por nome e mascaramento

    [Fact]
    public async Task A_reference_to_a_missing_secret_is_a_configuration_error_that_names_it()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN");
        await using var scope = factory.Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<ISecretResolver>().ResolveAsync(["SHEETS_TOKEN", "NAO_EXISTE"]);

        var error = Assert.Single(result.Errors);
        Assert.Equal("Secret.ReferenceNotFound", error.Code);
        Assert.Contains("NAO_EXISTE", error.Description);
    }

    [Fact]
    public async Task Masker_from_the_container_hides_secrets_created_through_the_api()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN");
        await using var scope = factory.Services.CreateAsyncScope();

        var masker = await scope.ServiceProvider.GetRequiredService<ISecretMaskerFactory>().CreateAsync();

        Assert.Equal("O Claude respondeu: ••••", masker.Mask($"O Claude respondeu: {Plaintext}"));
    }

    [Fact]
    public async Task Logs_never_contain_a_secret_value_even_when_the_request_is_refused()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAsync(client, "SHEETS_TOKEN");                                  // criado
        await CreateAsync(client, "SHEETS_TOKEN", "segundo-valor-duplicado-77");    // 409
        await CreateAsync(client, "nome inválido", "terceiro-valor-recusado-88");   // 400
        await client.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { value = "quarto-valor-trocado-99" });
        await client.PutAsJsonAsync($"{Url}/NAO_EXISTE", new { value = "quinto-valor-404-55" });

        var paths = factory.Services.GetRequiredService<NoctuaPaths>();
        var logs = Directory.GetFiles(paths.Logs);
        Assert.NotEmpty(logs);
        foreach (var file in logs)
        {
            await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var content = await reader.ReadToEndAsync();
            foreach (var value in new[] { Plaintext, "segundo-valor-duplicado-77", "terceiro-valor-recusado-88", "quarto-valor-trocado-99", "quinto-valor-404-55" })
                Assert.DoesNotContain(value, content);
        }
    }

    // ---------- chaves de proteção locais

    [Fact]
    public async Task A_database_copied_without_the_keys_shows_the_secrets_as_unreadable()
    {
        // Instância A: cria o segredo e deixa o banco completo num único arquivo.
        var homeA = new TempDirectory();
        var factoryA = NewFactory(home: homeA);
        var token = await factoryA.GetTokenAsync();
        using (var clientA = await factoryA.CreateAuthenticatedClientAsync(token))
            await CreateAsync(clientA, "SHEETS_TOKEN", description: "Veio da máquina A");
        await using (var scope = factoryA.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>()
                .Database.ExecuteSqlRawAsync("PRAGMA wal_checkpoint(TRUNCATE);");

        // Instância B: só o noctua.db, sem a pasta keys.
        var homeB = new TempDirectory();
        File.Copy(Path.Combine(homeA.Path, "noctua.db"), Path.Combine(homeB.Path, "noctua.db"));
        var factoryB = NewFactory(home: homeB);
        using var clientB = await factoryB.CreateAuthenticatedClientAsync(token);

        // Lista e detalhe mostram o segredo como ilegível…
        using var list = await (await clientB.GetAsync(Url)).ReadJsonAsync();
        var item = Assert.Single(list.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("SHEETS_TOKEN", item.GetProperty("name").GetString());
        Assert.False(item.GetProperty("readable").GetBoolean());
        using var detail = await (await clientB.GetAsync($"{Url}/SHEETS_TOKEN")).ReadJsonAsync();
        Assert.False(detail.RootElement.GetProperty("readable").GetBoolean());

        // …a resolução falha com erro que pede para cadastrar de novo…
        await using (var scope = factoryB.Services.CreateAsyncScope())
        {
            var resolved = await scope.ServiceProvider.GetRequiredService<ISecretResolver>().ResolveAsync(["SHEETS_TOKEN"]);
            var error = Assert.Single(resolved.Errors);
            Assert.Equal("Secret.Unreadable", error.Code);
            Assert.Contains("Cadastre o valor de novo", error.Description);
        }

        // …e o mascarador simplesmente ignora o que não consegue ler.
        await using (var scope = factoryB.Services.CreateAsyncScope())
        {
            var masker = await scope.ServiceProvider.GetRequiredService<ISecretMaskerFactory>().CreateAsync();
            Assert.Equal("texto qualquer", masker.Mask("texto qualquer"));
        }

        // Recadastrar o valor (com as chaves desta máquina) resolve.
        var fixedUp = await clientB.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { value = "novo-valor-da-maquina-b" });
        using var fixedJson = await fixedUp.ReadJsonAsync();
        Assert.True(fixedJson.RootElement.GetProperty("readable").GetBoolean());
        Assert.Equal("novo-valor-da-maquina-b", await ResolveAsync(factoryB, "SHEETS_TOKEN"));
    }

    // ---------- acesso

    [Fact]
    public async Task Every_secret_route_requires_the_token()
    {
        using var factory = NewFactory();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Url}/SHEETS_TOKEN")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await CreateAsync(anonymous, "SHEETS_TOKEN")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync($"{Url}/SHEETS_TOKEN", new { value = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync($"{Url}/SHEETS_TOKEN")).StatusCode);
    }
}
