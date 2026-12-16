using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.SignalR.Client;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Cartões e itens avisam o hub de qualquer origem; a API é a origem usada aqui.</summary>
public class BoardAndTodoRealtimeTests : IDisposable
{
    private readonly NoctuaWebApplicationFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private static async Task<JsonElement> NextAsync(Task<JsonElement> pending)
        => await pending.WaitAsync(Timeout);

    /// <summary>Registra o próximo evento com esse nome e devolve a tarefa que o espera.</summary>
    private static Task<JsonElement> Listen(HubConnection connection, string eventName, Func<JsonElement, bool>? filter = null)
    {
        var source = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>(eventName, payload =>
        {
            if (filter is null || filter(payload))
                source.TrySetResult(payload);
        });
        return source.Task;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        using var json = await response.ReadJsonAsync();
        return json.RootElement.Clone();
    }

    [Fact]
    public async Task Card_changes_reach_the_connected_ui_from_create_to_delete()
    {
        var token = await _factory.GetTokenAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync(token);
        await using var hub = HubClient.Build(_factory, token);

        var board = await ReadAsync(await client.PostAsJsonAsync("/api/v1/boards", new { name = "Kerdos" }));
        var boardId = board.GetProperty("id").GetGuid();
        var columns = board.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).ToArray();

        var changes = new List<(Guid CardId, Guid BoardId, string Change)>();
        var seen = new SemaphoreSlim(0);
        hub.On<JsonElement>("CardChanged", payload =>
        {
            lock (changes)
                changes.Add((payload.GetProperty("cardId").GetGuid(), payload.GetProperty("boardId").GetGuid(), payload.GetProperty("change").GetString()!));
            seen.Release();
        });
        await hub.StartAsync();

        var card = await ReadAsync(await client.PostAsJsonAsync($"/api/v1/boards/{boardId}/cards", new { columnId = columns[0], title = "x" }));
        var cardId = card.GetProperty("id").GetGuid();
        await client.PutAsJsonAsync($"/api/v1/boards/{boardId}/cards/{cardId}", new { title = "y" });
        await client.PostAsJsonAsync($"/api/v1/boards/{boardId}/cards/{cardId}/move", new { columnId = columns[1], index = 0 });
        await client.PostAsync($"/api/v1/boards/{boardId}/cards/{cardId}/archive", null);
        await client.DeleteAsync($"/api/v1/boards/{boardId}/cards/{cardId}");

        for (var i = 0; i < 5; i++)
            Assert.True(await seen.WaitAsync(Timeout), "evento esperado não chegou");
        lock (changes)
        {
            Assert.Equal(["Created", "Updated", "Moved", "Archived", "Deleted"], changes.Select(c => c.Change).ToArray());
            Assert.All(changes, c => { Assert.Equal(cardId, c.CardId); Assert.Equal(boardId, c.BoardId); });
        }
    }

    [Fact]
    public async Task Todo_item_changes_reach_the_connected_ui_including_the_completion_from_another_tab()
    {
        var token = await _factory.GetTokenAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync(token);
        await using var otherTab = HubClient.Build(_factory, token);

        var list = await ReadAsync(await client.PostAsJsonAsync("/api/v1/todo-lists", new { name = "Pessoal" }));
        var listId = list.GetProperty("id").GetGuid();
        var created = Listen(otherTab, "TodoItemChanged", p => p.GetProperty("change").GetString() == "Created");
        var completed = Listen(otherTab, "TodoItemChanged", p => p.GetProperty("change").GetString() == "Completed");
        var deleted = Listen(otherTab, "TodoItemChanged", p => p.GetProperty("change").GetString() == "Deleted");
        await otherTab.StartAsync();

        var item = await ReadAsync(await client.PostAsJsonAsync($"/api/v1/todo-lists/{listId}/items", new { title = "Atualizar README" }));
        var itemId = item.GetProperty("id").GetGuid();
        await client.PostAsync($"/api/v1/todo-lists/{listId}/items/{itemId}/toggle", null);
        await client.DeleteAsync($"/api/v1/todo-lists/{listId}/items/{itemId}");

        foreach (var payload in new[] { await NextAsync(created), await NextAsync(completed), await NextAsync(deleted) })
        {
            Assert.Equal(itemId, payload.GetProperty("itemId").GetGuid());
            Assert.Equal(listId, payload.GetProperty("todoListId").GetGuid());
        }
    }

    [Fact]
    public async Task Failed_requests_publish_nothing()
    {
        var token = await _factory.GetTokenAsync();
        using var client = await _factory.CreateAuthenticatedClientAsync(token);
        await using var hub = HubClient.Build(_factory, token);
        var board = await ReadAsync(await client.PostAsJsonAsync("/api/v1/boards", new { name = "Kerdos" }));
        var boardId = board.GetProperty("id").GetGuid();
        var received = 0;
        hub.On<JsonElement>("CardChanged", _ => Interlocked.Increment(ref received));
        await hub.StartAsync();

        await client.PostAsJsonAsync($"/api/v1/boards/{boardId}/cards", new { columnId = Guid.NewGuid(), title = "x" });   // coluna inexistente
        await client.PostAsJsonAsync($"/api/v1/boards/{boardId}/cards", new { columnId = board.GetProperty("columns")[0].GetProperty("id").GetGuid(), title = "" });
        await Task.Delay(300);

        Assert.Equal(0, Volatile.Read(ref received));
    }
}
