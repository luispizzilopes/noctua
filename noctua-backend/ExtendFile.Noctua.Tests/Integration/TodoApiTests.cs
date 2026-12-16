using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class TodoApiTests : IDisposable
{
    private const string Url = "/api/v1/todo-lists";

    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
    }

    private NoctuaWebApplicationFactory NewFactory(Action<IServiceCollection>? configure = null)
    {
        var factory = new NoctuaWebApplicationFactory { ConfigureServices = configure };
        _disposables.Add(factory);
        return factory;
    }

    private static async Task<JsonElement> ReadOkAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.Clone();
    }

    private static async Task<Guid> CreateListAsync(HttpClient client, string name = "Pessoal")
        => (await ReadOkAsync(await client.PostAsJsonAsync(Url, new { name }))).GetProperty("id").GetGuid();

    private static async Task<JsonElement> AddItemAsync(HttpClient client, Guid listId, string title)
        => await ReadOkAsync(await client.PostAsJsonAsync($"{Url}/{listId}/items", new { title }));

    private static async Task<JsonElement[]> ItemsAsync(HttpClient client, Guid listId, bool includeCompleted = true)
    {
        var page = await ReadOkAsync(await client.GetAsync($"{Url}/{listId}/items?includeCompleted={includeCompleted.ToString().ToLowerInvariant()}"));
        return page.GetProperty("items").EnumerateArray().Select(e => e.Clone()).ToArray();
    }

    private static string[] Titles(IEnumerable<JsonElement> items) => items.Select(i => i.GetProperty("title").GetString()!).ToArray();

    // ---------- listas

    [Fact]
    public async Task List_is_created_listed_and_detailed()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var id = await CreateListAsync(client, "  Pessoal ");
        await CreateListAsync(client, "Agenda");

        var detail = await ReadOkAsync(await client.GetAsync($"{Url}/{id}"));
        var page = await ReadOkAsync(await client.GetAsync(Url));
        Assert.Equal("Pessoal", detail.GetProperty("name").GetString());
        Assert.Equal(["Agenda", "Pessoal"], page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToArray());
    }

    [Fact]
    public async Task Duplicate_name_ignoring_case_is_409_and_blank_name_is_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateListAsync(client, "Pessoal");

        var duplicate = await client.PostAsJsonAsync(Url, new { name = "PESSOAL" });
        var blank = await client.PostAsJsonAsync(Url, new { name = " " });

        await duplicate.AssertProblemAsync(HttpStatusCode.Conflict, "TodoList.NameInUse");
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
    }

    [Fact]
    public async Task Unknown_list_is_404_everywhere()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var missing = Guid.NewGuid();

        await (await client.GetAsync($"{Url}/{missing}")).AssertProblemAsync(HttpStatusCode.NotFound, "TodoList.NotFound");
        await (await client.DeleteAsync($"{Url}/{missing}")).AssertProblemAsync(HttpStatusCode.NotFound, "TodoList.NotFound");
        await (await client.GetAsync($"{Url}/{missing}/items")).AssertProblemAsync(HttpStatusCode.NotFound, "TodoList.NotFound");
        await (await client.PostAsJsonAsync($"{Url}/{missing}/items", new { title = "x" })).AssertProblemAsync(HttpStatusCode.NotFound, "TodoList.NotFound");
    }

    [Fact]
    public async Task Deleting_a_list_removes_its_items()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);
        await AddItemAsync(client, id, "x");

        var deleted = await client.DeleteAsync($"{Url}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await (await client.GetAsync($"{Url}/{id}/items")).AssertProblemAsync(HttpStatusCode.NotFound, "TodoList.NotFound");
    }

    [Fact]
    public async Task List_used_by_an_active_automation_is_409_citing_it()
    {
        using var factory = NewFactory(services => services.AddSingleton<IDestinationUsageChecker>(new FakeDestinationUsageChecker("Atualizar planilha")));
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);

        var response = await client.DeleteAsync($"{Url}/{id}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "TodoList.InUse");
        Assert.Contains("Atualizar planilha", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Url}/{id}")).StatusCode);
    }

    // ---------- itens

    [Fact]
    public async Task Manual_item_is_pending_without_run_links_and_goes_to_the_end()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);
        await AddItemAsync(client, id, "primeiro");

        var item = await ReadOkAsync(await client.PostAsJsonAsync($"{Url}/{id}/items", new
        {
            title = "Atualizar README",
            summary = "Seção de instalação",
            labels = new[] { "docs" },
            artifacts = new[] { new { kind = "File", label = "README", target = "/tmp/README.md" } }
        }));

        Assert.Equal("Pending", item.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("completedAtUtc").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("runId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("runState").ValueKind);
        Assert.Equal(["primeiro", "Atualizar README"], Titles(await ItemsAsync(client, id)));
        var stored = (await ItemsAsync(client, id))[1];
        Assert.Equal("docs", stored.GetProperty("labels")[0].GetString());
        Assert.Equal("File", stored.GetProperty("artifacts")[0].GetProperty("kind").GetString());
    }

    [Fact]
    public async Task Toggle_completes_with_a_date_then_reopens()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);
        var item = await AddItemAsync(client, id, "x");
        var itemId = item.GetProperty("id").GetGuid();

        var completed = await ReadOkAsync(await client.PostAsync($"{Url}/{id}/items/{itemId}/toggle", null));
        var pendingOnly = await ItemsAsync(client, id, includeCompleted: false);
        var reopened = await ReadOkAsync(await client.PostAsync($"{Url}/{id}/items/{itemId}/toggle", null));

        Assert.Equal("Completed", completed.GetProperty("status").GetString());
        Assert.Equal(DateTimeKind.Utc, completed.GetProperty("completedAtUtc").GetDateTime().Kind);
        Assert.Empty(pendingOnly);
        Assert.Equal("Pending", reopened.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, reopened.GetProperty("completedAtUtc").ValueKind);
        Assert.Single(await ItemsAsync(client, id, includeCompleted: false));
    }

    [Fact]
    public async Task Update_replaces_the_content_and_keeps_the_status()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);
        var itemId = (await AddItemAsync(client, id, "Antes")).GetProperty("id").GetGuid();
        await client.PostAsync($"{Url}/{id}/items/{itemId}/toggle", null);

        var updated = await ReadOkAsync(await client.PutAsJsonAsync($"{Url}/{id}/items/{itemId}", new { title = "Depois", summary = "novo" }));
        var blank = await client.PutAsJsonAsync($"{Url}/{id}/items/{itemId}", new { title = "" });

        Assert.Equal("Depois", updated.GetProperty("title").GetString());
        Assert.Equal("Completed", updated.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
    }

    [Fact]
    public async Task Item_of_another_list_is_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var one = await CreateListAsync(client, "Um");
        var two = await CreateListAsync(client, "Dois");
        var itemId = (await AddItemAsync(client, one, "x")).GetProperty("id").GetGuid();

        await (await client.PostAsync($"{Url}/{two}/items/{itemId}/toggle", null)).AssertProblemAsync(HttpStatusCode.NotFound, "TodoItem.NotFound");
        await (await client.DeleteAsync($"{Url}/{two}/items/{itemId}")).AssertProblemAsync(HttpStatusCode.NotFound, "TodoItem.NotFound");
        await (await client.PutAsJsonAsync($"{Url}/{two}/items/{itemId}", new { title = "x" })).AssertProblemAsync(HttpStatusCode.NotFound, "TodoItem.NotFound");
    }

    [Fact]
    public async Task Items_are_moved_to_the_requested_index()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);
        var a = await AddItemAsync(client, id, "a");
        await AddItemAsync(client, id, "b");
        await AddItemAsync(client, id, "c");

        await client.PostAsJsonAsync($"{Url}/{id}/items/{a.GetProperty("id").GetGuid()}/move", new { index = 2 });
        Assert.Equal(["b", "c", "a"], Titles(await ItemsAsync(client, id)));
        await client.PostAsJsonAsync($"{Url}/{id}/items/{a.GetProperty("id").GetGuid()}/move", new { index = 0 });
        Assert.Equal(["a", "b", "c"], Titles(await ItemsAsync(client, id)));
        await client.PostAsJsonAsync($"{Url}/{id}/items/{a.GetProperty("id").GetGuid()}/move", new { index = 1 });
        Assert.Equal(["b", "a", "c"], Titles(await ItemsAsync(client, id)));
        var negative = await client.PostAsJsonAsync($"{Url}/{id}/items/{a.GetProperty("id").GetGuid()}/move", new { index = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
    }

    [Fact]
    public async Task Repeated_moves_between_the_same_neighbours_renormalize_and_keep_the_order()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);
        var first = await AddItemAsync(client, id, "primeiro");
        var last = await AddItemAsync(client, id, "ultimo");
        var mover = await AddItemAsync(client, id, "mover");

        for (var i = 0; i < 45; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"{Url}/{id}/items/{mover.GetProperty("id").GetGuid()}/move", new { index = 1 })).StatusCode);
            var other = i % 2 == 0 ? first : last;
            await client.PostAsJsonAsync($"{Url}/{id}/items/{other.GetProperty("id").GetGuid()}/move", new { index = i % 2 == 0 ? 0 : 2 });
        }

        var items = await ItemsAsync(client, id);
        var positions = items.Select(c => c.GetProperty("position").GetDouble()).ToArray();
        Assert.Equal(3, items.Length);
        Assert.Equal(positions.OrderBy(p => p).ToArray(), positions);
        Assert.Equal(3, positions.Distinct().Count());
    }

    [Fact]
    public async Task Item_is_deleted_and_then_404_and_items_are_paginated()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var id = await CreateListAsync(client);
        var items = new List<JsonElement>();
        foreach (var title in new[] { "1", "2", "3" })
            items.Add(await AddItemAsync(client, id, title));
        var itemId = items[0].GetProperty("id").GetGuid();

        var deleted = await client.DeleteAsync($"{Url}/{id}/items/{itemId}");
        var again = await client.DeleteAsync($"{Url}/{id}/items/{itemId}");
        var page = await ReadOkAsync(await client.GetAsync($"{Url}/{id}/items?page=2&pageSize=1"));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await again.AssertProblemAsync(HttpStatusCode.NotFound, "TodoItem.NotFound");
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
        Assert.Equal(["3"], Titles(page.GetProperty("items").EnumerateArray()));
    }

    [Fact]
    public async Task Routes_require_the_access_token()
    {
        using var factory = NewFactory();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Url}/{Guid.NewGuid()}/items")).StatusCode);
    }
}
