using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace ExtendFile.Noctua.Tests.Integration;

public class BoardApiTests : IDisposable
{
    private const string Url = "/api/v1/boards";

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

    private static async Task<JsonElement> CreateBoardAsync(HttpClient client, string name = "Kerdos", string[]? columns = null)
        => await ReadOkAsync(await client.PostAsJsonAsync(Url, new { name, columns }));

    private static Guid ColumnId(JsonElement board, string name)
        => board.GetProperty("columns").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name).GetProperty("id").GetGuid();

    private static string[] ColumnNames(JsonElement board)
        => board.GetProperty("columns").EnumerateArray().Select(c => c.GetProperty("name").GetString()!).ToArray();

    private static async Task<JsonElement> CreateCardAsync(HttpClient client, Guid boardId, Guid columnId, string title)
        => await ReadOkAsync(await client.PostAsJsonAsync($"{Url}/{boardId}/cards", new { columnId, title }));

    private static async Task<JsonElement[]> CardsAsync(HttpClient client, Guid boardId, Guid? columnId = null, bool includeArchived = false)
    {
        var query = $"?includeArchived={includeArchived.ToString().ToLowerInvariant()}" + (columnId is null ? "" : $"&columnId={columnId}");
        var page = await ReadOkAsync(await client.GetAsync($"{Url}/{boardId}/cards{query}"));
        return page.GetProperty("items").EnumerateArray().Select(e => e.Clone()).ToArray();
    }

    private static string[] Titles(IEnumerable<JsonElement> cards) => cards.Select(c => c.GetProperty("title").GetString()!).ToArray();

    // ---------- quadros

    [Fact]
    public async Task Board_without_columns_is_created_with_the_four_defaults_in_order()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var board = await CreateBoardAsync(client);

        Assert.Equal("Kerdos", board.GetProperty("name").GetString());
        Assert.Equal(["A fazer", "Para revisar", "Problemas", "Concluído"], ColumnNames(board));
        var detail = await ReadOkAsync(await client.GetAsync($"{Url}/{board.GetProperty("id").GetGuid()}"));
        Assert.Equal(ColumnNames(board), ColumnNames(detail));
    }

    [Fact]
    public async Task Board_name_is_unique_ignoring_case_and_rename_checks_it_too()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateBoardAsync(client, "Kerdos");
        var other = await CreateBoardAsync(client, "Pessoal");
        var otherId = other.GetProperty("id").GetGuid();

        var duplicate = await client.PostAsJsonAsync(Url, new { name = "kerdos" });
        var rename = await client.PutAsJsonAsync($"{Url}/{otherId}", new { name = "KERDOS" });
        var sameName = await client.PutAsJsonAsync($"{Url}/{otherId}", new { name = "pessoal" });

        await duplicate.AssertProblemAsync(HttpStatusCode.Conflict, "Board.NameInUse");
        await rename.AssertProblemAsync(HttpStatusCode.Conflict, "Board.NameInUse");
        Assert.Equal(HttpStatusCode.OK, sameName.StatusCode);
    }

    [Fact]
    public async Task Invalid_board_requests_are_400_and_repeated_column_names_are_409()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Url, new { name = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Url, new { name = "X", columns = new[] { "a", " " } })).StatusCode);
        await (await client.PostAsJsonAsync(Url, new { name = "X", columns = new[] { "a", "A" } }))
            .AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.NameInUse");
    }

    [Fact]
    public async Task Unknown_board_is_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        await (await client.GetAsync($"{Url}/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "Board.NotFound");
        await (await client.PutAsJsonAsync($"{Url}/{Guid.NewGuid()}", new { name = "X" })).AssertProblemAsync(HttpStatusCode.NotFound, "Board.NotFound");
        await (await client.DeleteAsync($"{Url}/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "Board.NotFound");
    }

    [Fact]
    public async Task Boards_are_listed_by_name_with_their_columns()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateBoardAsync(client, "Zeta", ["Único"]);
        await CreateBoardAsync(client, "Alfa");

        var page = await ReadOkAsync(await client.GetAsync(Url));

        var items = page.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(["Alfa", "Zeta"], items.Select(i => i.GetProperty("name").GetString()!).ToArray());
        Assert.Equal(["Único"], ColumnNames(items[1]));
        Assert.Equal(2, page.GetProperty("totalCount").GetInt32());
    }

    // ---------- colunas

    [Fact]
    public async Task Columns_are_added_renamed_and_reordered_and_persist()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client, columns: ["A", "B", "C"]);
        var id = board.GetProperty("id").GetGuid();

        var added = await ReadOkAsync(await client.PostAsJsonAsync($"{Url}/{id}/columns", new { name = "D" }));
        var renamed = await ReadOkAsync(await client.PutAsJsonAsync($"{Url}/{id}/columns/{ColumnId(added, "B")}", new { name = "Bê" }));
        var order = new[] { "D", "C", "A", "Bê" }.Select(n => ColumnId(renamed, n)).ToArray();
        var reordered = await ReadOkAsync(await client.PutAsJsonAsync($"{Url}/{id}/columns/order", new { columnIds = order }));

        Assert.Equal(["A", "B", "C", "D"], ColumnNames(added));
        Assert.Equal(["A", "Bê", "C", "D"], ColumnNames(renamed));
        Assert.Equal(["D", "C", "A", "Bê"], ColumnNames(reordered));
        var stored = await ReadOkAsync(await client.GetAsync($"{Url}/{id}"));
        Assert.Equal(["D", "C", "A", "Bê"], ColumnNames(stored));
    }

    [Fact]
    public async Task Column_name_conflicts_are_409_and_incomplete_orders_are_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client, columns: ["A", "B"]);
        var id = board.GetProperty("id").GetGuid();

        var duplicate = await client.PostAsJsonAsync($"{Url}/{id}/columns", new { name = "a" });
        var rename = await client.PutAsJsonAsync($"{Url}/{id}/columns/{ColumnId(board, "A")}", new { name = "B" });
        var order = await client.PutAsJsonAsync($"{Url}/{id}/columns/order", new { columnIds = new[] { ColumnId(board, "A") } });
        var unknown = await client.PutAsJsonAsync($"{Url}/{id}/columns/{Guid.NewGuid()}", new { name = "X" });

        await duplicate.AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.NameInUse");
        await rename.AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.NameInUse");
        Assert.Equal(HttpStatusCode.BadRequest, order.StatusCode);
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "Board.Column.NotFound");
    }

    [Fact]
    public async Task Removing_a_column_with_cards_moves_them_to_the_destination_without_marking_them_as_moved_by_the_user()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var problems = ColumnId(board, "Problemas");
        var todo = ColumnId(board, "A fazer");
        foreach (var title in new[] { "p1", "p2", "p3" })
            await CreateCardAsync(client, id, problems, title);
        await CreateCardAsync(client, id, todo, "t1");

        var response = await client.DeleteAsync($"{Url}/{id}/columns/{problems}?destinationColumnId={todo}");

        var updated = await ReadOkAsync(response);
        Assert.DoesNotContain("Problemas", ColumnNames(updated));
        var cards = await CardsAsync(client, id, todo);
        Assert.Equal(4, cards.Length);
        Assert.Equal("t1", Titles(cards)[0]);                                  // os que já estavam ficam antes
        Assert.Equal(["p3", "p2", "p1"], Titles(cards.Skip(1)));               // mantêm a ordem relativa (p3 estava no topo)
        Assert.All(cards, c => Assert.False(c.GetProperty("movedByUser").GetBoolean()));
    }

    [Fact]
    public async Task Removing_a_column_with_cards_without_destination_is_409_and_changes_nothing()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var problems = ColumnId(board, "Problemas");
        await CreateCardAsync(client, id, problems, "p1");

        var response = await client.DeleteAsync($"{Url}/{id}/columns/{problems}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.NotEmpty");
        Assert.Equal(4, ColumnNames(await ReadOkAsync(await client.GetAsync($"{Url}/{id}"))).Length);
        Assert.Single(await CardsAsync(client, id, problems));
    }

    [Fact]
    public async Task Archived_cards_also_need_a_destination_and_follow_the_column()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var problems = ColumnId(board, "Problemas");
        var todo = ColumnId(board, "A fazer");
        var card = await CreateCardAsync(client, id, problems, "arquivado");
        await client.PostAsync($"{Url}/{id}/cards/{card.GetProperty("id").GetGuid()}/archive", null);

        var refused = await client.DeleteAsync($"{Url}/{id}/columns/{problems}");
        var allowed = await client.DeleteAsync($"{Url}/{id}/columns/{problems}?destinationColumnId={todo}");

        await refused.AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.NotEmpty");
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal(todo, (await CardsAsync(client, id, todo, includeArchived: true)).Single().GetProperty("columnId").GetGuid());
    }

    [Fact]
    public async Task Removing_the_only_column_is_409()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client, columns: ["Única"]);
        var id = board.GetProperty("id").GetGuid();

        var response = await client.DeleteAsync($"{Url}/{id}/columns/{ColumnId(board, "Única")}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.Last");
    }

    [Fact]
    public async Task Destination_from_another_board_or_equal_to_the_column_is_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client, "Um");
        var other = await CreateBoardAsync(client, "Dois");
        var id = board.GetProperty("id").GetGuid();
        var problems = ColumnId(board, "Problemas");

        var foreign = await client.DeleteAsync($"{Url}/{id}/columns/{problems}?destinationColumnId={ColumnId(other, "A fazer")}");
        var same = await client.DeleteAsync($"{Url}/{id}/columns/{problems}?destinationColumnId={problems}");

        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
    }

    [Fact]
    public async Task Column_used_as_an_automation_entry_is_409_citing_the_automation()
    {
        using var factory = NewFactory(services => services.AddSingleton<IColumnUsageChecker>(new FakeColumnUsageChecker("Novas features do Kerdos")));
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();

        var response = await client.DeleteAsync($"{Url}/{id}/columns/{ColumnId(board, "Problemas")}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Board.Column.InUse");
        Assert.Contains("Novas features do Kerdos", await response.Content.ReadAsStringAsync());
        Assert.Equal(4, ColumnNames(await ReadOkAsync(await client.GetAsync($"{Url}/{id}"))).Length);
    }

    // ---------- exclusão do quadro

    [Fact]
    public async Task Deleting_a_board_removes_its_cards_too()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        await CreateCardAsync(client, id, ColumnId(board, "A fazer"), "x");

        var deleted = await client.DeleteAsync($"{Url}/{id}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await (await client.GetAsync($"{Url}/{id}")).AssertProblemAsync(HttpStatusCode.NotFound, "Board.NotFound");
        await (await client.GetAsync($"{Url}/{id}/cards")).AssertProblemAsync(HttpStatusCode.NotFound, "Board.NotFound");
    }

    [Fact]
    public async Task Board_used_by_an_active_automation_is_409_citing_it()
    {
        using var factory = NewFactory(services => services.AddSingleton<IDestinationUsageChecker>(new FakeDestinationUsageChecker("Novas features do Kerdos")));
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();

        var response = await client.DeleteAsync($"{Url}/{id}");

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "Board.InUse");
        Assert.Contains("Novas features do Kerdos", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{Url}/{id}")).StatusCode);
    }

    // ---------- cartões

    [Fact]
    public async Task Manual_card_is_created_on_top_of_the_column_without_run_links()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var todo = ColumnId(board, "A fazer");
        await CreateCardAsync(client, id, todo, "antigo");

        var created = await ReadOkAsync(await client.PostAsJsonAsync($"{Url}/{id}/cards", new
        {
            columnId = todo,
            title = "Revisar contrato",
            summary = "Cláusula 4",
            labels = new[] { "jurídico" },
            date = "2026-12-20T00:00:00Z",
            artifacts = new[] { new { kind = "Link", label = "Minuta", target = "https://exemplo.com/minuta" } }
        }));

        Assert.Equal("Revisar contrato", created.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("runId").ValueKind);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("automationId").ValueKind);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("runState").ValueKind);
        Assert.False(created.GetProperty("movedByUser").GetBoolean());
        Assert.Equal("jurídico", created.GetProperty("labels")[0].GetString());
        Assert.Equal("Link", created.GetProperty("artifacts")[0].GetProperty("kind").GetString());
        Assert.Equal(["Revisar contrato", "antigo"], Titles(await CardsAsync(client, id, todo)));
    }

    [Fact]
    public async Task Card_content_round_trips_through_the_database()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var created = await ReadOkAsync(await client.PostAsJsonAsync($"{Url}/{id}/cards", new
        {
            columnId = ColumnId(board, "A fazer"),
            title = "Com tudo",
            labels = new[] { "a", "b" },
            artifacts = new[] { new { kind = "PullRequest", label = "PR 7", target = "https://github.com/x/y/pull/7" } }
        }));

        var loaded = await ReadOkAsync(await client.GetAsync($"{Url}/{id}/cards/{created.GetProperty("id").GetGuid()}"));

        Assert.Equal(["a", "b"], loaded.GetProperty("labels").EnumerateArray().Select(l => l.GetString()!).ToArray());
        Assert.Equal("PullRequest", loaded.GetProperty("artifacts")[0].GetProperty("kind").GetString());
        Assert.Equal("https://github.com/x/y/pull/7", loaded.GetProperty("artifacts")[0].GetProperty("target").GetString());
    }

    [Fact]
    public async Task Card_in_a_column_of_another_board_or_with_a_blank_title_is_rejected()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client, "Um");
        var other = await CreateBoardAsync(client, "Dois");
        var id = board.GetProperty("id").GetGuid();

        var foreign = await client.PostAsJsonAsync($"{Url}/{id}/cards", new { columnId = ColumnId(other, "A fazer"), title = "X" });
        var blank = await client.PostAsJsonAsync($"{Url}/{id}/cards", new { columnId = ColumnId(board, "A fazer"), title = " " });
        var noBoard = await client.PostAsJsonAsync($"{Url}/{Guid.NewGuid()}/cards", new { columnId = ColumnId(board, "A fazer"), title = "X" });

        await foreign.AssertProblemAsync(HttpStatusCode.NotFound, "Board.Column.NotFound");
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        await noBoard.AssertProblemAsync(HttpStatusCode.NotFound, "Board.NotFound");
    }

    [Fact]
    public async Task Update_replaces_the_content_and_card_of_another_board_is_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client, "Um");
        var other = await CreateBoardAsync(client, "Dois");
        var id = board.GetProperty("id").GetGuid();
        var card = await CreateCardAsync(client, id, ColumnId(board, "A fazer"), "Antes");
        var cardId = card.GetProperty("id").GetGuid();

        var updated = await ReadOkAsync(await client.PutAsJsonAsync($"{Url}/{id}/cards/{cardId}", new { title = "Depois", summary = "novo", labels = new[] { "x" } }));
        var wrongBoard = await client.PutAsJsonAsync($"{Url}/{other.GetProperty("id").GetGuid()}/cards/{cardId}", new { title = "Invasor" });

        Assert.Equal("Depois", updated.GetProperty("title").GetString());
        Assert.Equal("novo", updated.GetProperty("summary").GetString());
        await wrongBoard.AssertProblemAsync(HttpStatusCode.NotFound, "Card.NotFound");
        Assert.Equal("Depois", (await ReadOkAsync(await client.GetAsync($"{Url}/{id}/cards/{cardId}"))).GetProperty("title").GetString());
    }

    [Fact]
    public async Task User_move_goes_to_the_requested_index_and_marks_the_card()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var todo = ColumnId(board, "A fazer");
        var review = ColumnId(board, "Para revisar");
        var mover = await CreateCardAsync(client, id, todo, "mover");
        foreach (var title in new[] { "r3", "r2", "r1" })
            await CreateCardAsync(client, id, review, title);               // cada um entra no topo: r1, r2, r3

        var moved = await ReadOkAsync(await client.PostAsJsonAsync($"{Url}/{id}/cards/{mover.GetProperty("id").GetGuid()}/move", new { columnId = review, index = 1 }));

        Assert.True(moved.GetProperty("movedByUser").GetBoolean());
        Assert.Equal(review, moved.GetProperty("columnId").GetGuid());
        Assert.Equal(["r1", "mover", "r2", "r3"], Titles(await CardsAsync(client, id, review)));
        Assert.Empty(await CardsAsync(client, id, todo));
    }

    [Fact]
    public async Task Move_to_the_top_the_end_and_beyond_the_end_works()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var todo = ColumnId(board, "A fazer");
        var c = await CreateCardAsync(client, id, todo, "c");
        var b = await CreateCardAsync(client, id, todo, "b");
        var a = await CreateCardAsync(client, id, todo, "a");                    // a, b, c

        await client.PostAsJsonAsync($"{Url}/{id}/cards/{a.GetProperty("id").GetGuid()}/move", new { columnId = todo, index = 99 });
        Assert.Equal(["b", "c", "a"], Titles(await CardsAsync(client, id, todo)));
        await client.PostAsJsonAsync($"{Url}/{id}/cards/{a.GetProperty("id").GetGuid()}/move", new { columnId = todo, index = 0 });
        Assert.Equal(["a", "b", "c"], Titles(await CardsAsync(client, id, todo)));
        await client.PostAsJsonAsync($"{Url}/{id}/cards/{c.GetProperty("id").GetGuid()}/move", new { columnId = todo, index = 1 });
        Assert.Equal(["a", "c", "b"], Titles(await CardsAsync(client, id, todo)));
        _ = b;
    }

    [Fact]
    public async Task Repeated_moves_between_the_same_neighbours_renormalize_and_keep_the_order()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var todo = ColumnId(board, "A fazer");
        var last = await CreateCardAsync(client, id, todo, "fim");
        var first = await CreateCardAsync(client, id, todo, "inicio");             // inicio, fim
        var mover = await CreateCardAsync(client, id, todo, "mover");              // mover, inicio, fim

        // Encosta o cartão repetidamente no vizinho de cima, dividindo ao meio o espaço até acabar (mais de 30 vezes).
        for (var i = 0; i < 45; i++)
        {
            var response = await client.PostAsJsonAsync($"{Url}/{id}/cards/{mover.GetProperty("id").GetGuid()}/move", new { columnId = todo, index = 1 });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var other = i % 2 == 0 ? first : last;
            await client.PostAsJsonAsync($"{Url}/{id}/cards/{other.GetProperty("id").GetGuid()}/move", new { columnId = todo, index = i % 2 == 0 ? 0 : 2 });
        }

        var cards = await CardsAsync(client, id, todo);
        Assert.Equal(3, cards.Length);
        var positions = cards.Select(c => c.GetProperty("position").GetDouble()).ToArray();
        Assert.Equal(positions.OrderBy(p => p).ToArray(), positions);
        Assert.Equal(3, positions.Distinct().Count());
        Assert.All(positions.Zip(positions.Skip(1)), pair => Assert.True(pair.Second - pair.First > 1e-9));
    }

    [Fact]
    public async Task Move_to_a_column_of_another_board_is_404_and_negative_index_is_400()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client, "Um");
        var other = await CreateBoardAsync(client, "Dois");
        var id = board.GetProperty("id").GetGuid();
        var card = await CreateCardAsync(client, id, ColumnId(board, "A fazer"), "x");
        var path = $"{Url}/{id}/cards/{card.GetProperty("id").GetGuid()}/move";

        var foreign = await client.PostAsJsonAsync(path, new { columnId = ColumnId(other, "A fazer"), index = 0 });
        var negative = await client.PostAsJsonAsync(path, new { columnId = ColumnId(board, "A fazer"), index = -1 });

        await foreign.AssertProblemAsync(HttpStatusCode.NotFound, "Board.Column.NotFound");
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
        Assert.False((await ReadOkAsync(await client.GetAsync($"{Url}/{id}/cards/{card.GetProperty("id").GetGuid()}"))).GetProperty("movedByUser").GetBoolean());
    }

    [Fact]
    public async Task Archived_cards_leave_the_board_view_but_stay_queryable_and_are_read_only()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var todo = ColumnId(board, "A fazer");
        var card = await CreateCardAsync(client, id, todo, "velho");
        var cardId = card.GetProperty("id").GetGuid();
        await CreateCardAsync(client, id, todo, "novo");

        var archived = await ReadOkAsync(await client.PostAsync($"{Url}/{id}/cards/{cardId}/archive", null));
        var update = await client.PutAsJsonAsync($"{Url}/{id}/cards/{cardId}", new { title = "x" });
        var move = await client.PostAsJsonAsync($"{Url}/{id}/cards/{cardId}/move", new { columnId = todo, index = 0 });

        Assert.NotEqual(JsonValueKind.Null, archived.GetProperty("archivedAtUtc").ValueKind);
        Assert.Equal(["novo"], Titles(await CardsAsync(client, id, todo)));
        Assert.Equal(2, (await CardsAsync(client, id, todo, includeArchived: true)).Length);
        await update.AssertProblemAsync(HttpStatusCode.Conflict, "Card.Archived");
        await move.AssertProblemAsync(HttpStatusCode.Conflict, "Card.Archived");
    }

    [Fact]
    public async Task Card_is_deleted_and_then_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var card = await CreateCardAsync(client, id, ColumnId(board, "A fazer"), "x");
        var cardId = card.GetProperty("id").GetGuid();

        var deleted = await client.DeleteAsync($"{Url}/{id}/cards/{cardId}");
        var again = await client.DeleteAsync($"{Url}/{id}/cards/{cardId}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await again.AssertProblemAsync(HttpStatusCode.NotFound, "Card.NotFound");
    }

    [Fact]
    public async Task Cards_are_paginated_and_the_total_is_reported()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);
        var id = board.GetProperty("id").GetGuid();
        var todo = ColumnId(board, "A fazer");
        foreach (var title in new[] { "5", "4", "3", "2", "1" })
            await CreateCardAsync(client, id, todo, title);                       // 1..5 de cima para baixo

        var first = await ReadOkAsync(await client.GetAsync($"{Url}/{id}/cards?columnId={todo}&page=1&pageSize=2"));
        var third = await ReadOkAsync(await client.GetAsync($"{Url}/{id}/cards?columnId={todo}&page=3&pageSize=2"));

        Assert.Equal(5, first.GetProperty("totalCount").GetInt32());
        Assert.Equal(["1", "2"], Titles(first.GetProperty("items").EnumerateArray()));
        Assert.Equal(["5"], Titles(third.GetProperty("items").EnumerateArray()));
    }

    [Fact]
    public async Task Listing_cards_of_an_unknown_column_is_404()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var board = await CreateBoardAsync(client);

        var response = await client.GetAsync($"{Url}/{board.GetProperty("id").GetGuid()}/cards?columnId={Guid.NewGuid()}");

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "Board.Column.NotFound");
    }

    [Fact]
    public async Task Routes_require_the_access_token()
    {
        using var factory = NewFactory();
        await factory.GetTokenAsync();
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"{Url}/{Guid.NewGuid()}/cards")).StatusCode);
    }
}
