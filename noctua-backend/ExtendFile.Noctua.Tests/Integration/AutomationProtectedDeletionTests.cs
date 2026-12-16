using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// Os cadastros de apoio só podem ser excluídos quando nenhuma automação ativa os usa (RN-K04 e afins): com os
/// verificadores reais no lugar dos nulos, as exclusões protegidas passam a responder 409 citando a automação.
/// </summary>
public class AutomationProtectedDeletionTests : IDisposable
{
    private const string Url = "/api/v1/automations";

    private readonly TempDirectory _temp = new();
    private readonly List<IDisposable> _disposables = new();

    public void Dispose()
    {
        foreach (var disposable in _disposables)
            disposable.Dispose();
        _temp.Dispose();
    }

    private NoctuaWebApplicationFactory NewFactory()
    {
        var fake = FakeClaude.Create(_temp);
        var factory = new NoctuaWebApplicationFactory { ConfigureServices = services => services.AddSingleton(ClaudeTestKit.Settings(fake.ScriptPath)) };
        _disposables.Add(factory);
        return factory;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await response.ReadJsonAsync();
        return json.RootElement.Clone();
    }

    private async Task<Guid> CreateWorkspaceAsync(HttpClient client)
    {
        var folder = _temp.Combine("ws-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(folder);
        return (await ReadAsync(await client.PostAsJsonAsync("/api/v1/workspaces", new { name = "Planilhas", path = folder }))).GetProperty("id").GetGuid();
    }

    private static async Task<(Guid BoardId, Guid ColumnId)> CreateBoardAsync(HttpClient client)
    {
        var board = await ReadAsync(await client.PostAsJsonAsync("/api/v1/boards", new { name = "Kerdos" }));
        return (board.GetProperty("id").GetGuid(), board.GetProperty("columns")[0].GetProperty("id").GetGuid());
    }

    private static async Task<Guid> ProfileIdAsync(HttpClient client, string name)
    {
        var page = await ReadAsync(await client.GetAsync("/api/v1/model-profiles"));
        return page.GetProperty("items").EnumerateArray().Single(p => p.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();
    }

    /// <summary>Uma automação Ativa que usa tudo: espaço, segredo, perfil (na etapa), destino, coluna de entrada.</summary>
    private async Task<(Guid Automation, Guid Workspace, Guid Board, Guid Column, Guid Profile)> ActiveAutomationAsync(HttpClient client)
    {
        var workspaceId = await CreateWorkspaceAsync(client);
        var (boardId, columnId) = await CreateBoardAsync(client);
        var profileId = await ProfileIdAsync(client, "Profundo");
        await client.PostAsJsonAsync("/api/v1/secrets", new { name = "SHEETS_TOKEN", value = "valor-secreto" });

        var created = await ReadAsync(await client.PostAsJsonAsync(Url, new
        {
            name = "Novas features do Kerdos",
            destination = new { kind = "Board", id = boardId },
            settings = new { entryColumns = new[] { new { state = "Failed", columnId } } },
            steps = new[]
            {
                new { key = "implementar", name = "Implementar", instruction = "Use {segredos.SHEETS_TOKEN}.", actionType = "Free", workspaceId, modelProfileId = profileId }
            },
            triggers = new[] { new { schedule = new { type = "Manual" } } }
        }));
        var id = created.GetProperty("id").GetGuid();
        var activated = await client.PostAsync($"{Url}/{id}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);
        return (id, workspaceId, boardId, columnId, profileId);
    }

    [Fact]
    public async Task Workspace_used_by_an_active_automation_cannot_be_deleted()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (_, workspaceId, _, _, _) = await ActiveAutomationAsync(client);

        var response = await client.DeleteAsync($"/api/v1/workspaces/{workspaceId}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Workspace.InUse");
        Assert.Contains("Novas features do Kerdos", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/workspaces/{workspaceId}")).StatusCode);
    }

    [Fact]
    public async Task Secret_referenced_by_an_active_automation_cannot_be_deleted()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await ActiveAutomationAsync(client);

        var response = await client.DeleteAsync("/api/v1/secrets/SHEETS_TOKEN");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Novas features do Kerdos", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Model_profile_used_by_a_step_cannot_be_deleted_and_the_conflict_cites_automation_and_step()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (_, _, _, _, profileId) = await ActiveAutomationAsync(client);

        var response = await client.DeleteAsync($"/api/v1/model-profiles/{profileId}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "ModelProfile.InUse");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Novas features do Kerdos", body);
        Assert.Contains("Implementar", body);
    }

    [Fact]
    public async Task Board_used_as_destination_and_its_entry_column_cannot_be_deleted()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (_, _, boardId, columnId, _) = await ActiveAutomationAsync(client);

        var column = await client.DeleteAsync($"/api/v1/boards/{boardId}/columns/{columnId}");
        var board = await client.DeleteAsync($"/api/v1/boards/{boardId}");

        await column.AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.InUse");
        await board.AssertProblemAsync(HttpStatusCode.Conflict, "Board.InUse");
        Assert.Contains("Novas features do Kerdos", await board.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Todo_list_used_as_a_step_destination_cannot_be_deleted()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (_, boardId, _) = (Guid.Empty, (await CreateBoardAsync(client)).BoardId, 0);
        var list = await ReadAsync(await client.PostAsJsonAsync("/api/v1/todo-lists", new { name = "Pessoal" }));
        var listId = list.GetProperty("id").GetGuid();
        var created = await ReadAsync(await client.PostAsJsonAsync(Url, new
        {
            name = "Atualizar planilha",
            destination = new { kind = "Board", id = boardId },
            steps = new[]
            {
                new { key = "a", name = "A", instruction = "Faça.", actionType = "Free", destinationOverride = new { kind = "TodoList", id = listId } }
            },
            triggers = new[] { new { schedule = new { type = "Manual" } } }
        }));
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"{Url}/{created.GetProperty("id").GetGuid()}/activate", null)).StatusCode);

        var response = await client.DeleteAsync($"/api/v1/todo-lists/{listId}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "TodoList.InUse");
        Assert.Contains("Atualizar planilha", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Once_the_automation_is_no_longer_active_everything_it_used_can_be_deleted_again()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (automationId, workspaceId, boardId, columnId, profileId) = await ActiveAutomationAsync(client);
        Assert.Equal(HttpStatusCode.Conflict, (await client.DeleteAsync($"/api/v1/workspaces/{workspaceId}")).StatusCode);

        await client.PostAsync($"{Url}/{automationId}/pause", null);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/workspaces/{workspaceId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/v1/secrets/SHEETS_TOKEN")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/model-profiles/{profileId}")).StatusCode);
        var otherColumn = await OtherColumnAsync(client, boardId, columnId);
        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/boards/{boardId}/columns/{columnId}?destinationColumnId={otherColumn}")).StatusCode);   // devolve o quadro atualizado
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/boards/{boardId}")).StatusCode);
    }

    private static async Task<Guid> OtherColumnAsync(HttpClient client, Guid boardId, Guid columnId)
    {
        var board = await ReadAsync(await client.GetAsync($"/api/v1/boards/{boardId}"));
        return board.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("id").GetGuid()).First(id => id != columnId);
    }

    [Fact]
    public async Task A_deleted_automation_frees_what_it_used()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var (automationId, workspaceId, _, _, _) = await ActiveAutomationAsync(client);
        var delete = new HttpRequestMessage(HttpMethod.Delete, $"{Url}/{automationId}") { Content = JsonContent.Create(new { confirm = true, keepHistory = true }) };

        Assert.Equal(HttpStatusCode.NoContent, (await client.SendAsync(delete)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/v1/workspaces/{workspaceId}")).StatusCode);
    }
}
