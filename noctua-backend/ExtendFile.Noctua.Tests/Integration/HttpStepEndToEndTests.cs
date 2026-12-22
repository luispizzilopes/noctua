using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// A etapa HTTP ponta a ponta: pipeline real, SQLite real, o cliente HTTP real contra um servidor local em porta efêmera e um
/// executor do Claude que registra qualquer chamada. Nada vai à internet e o Claude real nunca é chamado (RN-H01).
/// </summary>
public class HttpStepEndToEndTests : IAsyncLifetime
{
    private const string Secret = "token-do-fim-ao-fim-8Wm";

    private RunEngineKit _kit = null!;
    private readonly ScriptedClaudeRunner _claude = new();
    private HttpClient Client => _kit.Client;

    public async Task InitializeAsync()
    {
        _kit = await CreatePipelineAsync(new PipelineOptions { Runner = _claude });
        await _kit.SetLimitsAsync();
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private async Task AllowAsync(LocalHttpServer server)
        => (await Client.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = new[] { $"127.0.0.1:{server.Port}" } })).EnsureSuccessStatusCode();

    private async Task SecretAsync()
        => (await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "API_TOKEN", value = Secret })).EnsureSuccessStatusCode();

    private static Dictionary<string, object?> HttpStep(
        string key, string method, string url, object[]? links = null, object[]? returnFields = null, object? body = null,
        object[]? headers = null, bool retry = false, string[]? query = null)
    {
        var step = Step(key, instruction: "", type: "Http");
        step["http"] = new { method, url, headers = headers ?? [], query = Array.Empty<object>(), body, retryNonIdempotent = retry };
        step["returnFields"] = returnFields;
        step["links"] = links;
        return step;
    }

    private async Task<Guid> ActivateAsync(object[] steps, object[]? variables = null)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Deploy " + Guid.NewGuid().ToString("N")[..6],
            steps, variables,
            triggers = new object[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = await _kit.CreateBoardAsync() }
        });
        var created = await ReadAsync(response);
        var id = created.GetProperty("id").GetGuid();
        var activated = await Client.PostAsync($"/api/v1/automations/{id}/activate", null);
        Assert.True(activated.IsSuccessStatusCode, await activated.Content.ReadAsStringAsync());
        return id;
    }

    private async Task<Guid> RunToEndAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(created.IsError, created.IsError ? created.FirstError.Description : "");
        for (var guard = 0; guard < 60; guard++)
        {
            var run = await _kit.AdvanceAsync(created.Value.Id);
            if (run.State is not (RunState.Queued or RunState.Running))
                return created.Value.Id;
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        throw new InvalidOperationException("A execução não terminou.");
    }

    private static object StatusIs(string value) => new { kind = "Field", field = "status", @operator = "Equals", value };

    // ---------- 6.1 encadeamento e ramificação por status

    [Fact]
    public async Task One_step_creates_a_resource_the_next_uses_its_id_and_the_branch_follows_the_status()
    {
        await SecretAsync();
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request is { Method: "POST", Path: "/jobs" })
            {
                response.StatusCode = 201;
                await LocalHttpServer.Write(response, $$"""{"id":"42","estado":"criado","eco":"{{request.Headers["Authorization"]}}"}""");
            }
            else if (request.Path == "/jobs/42")
            {
                await LocalHttpServer.Write(response, """{"estado":"pronto"}""");
            }
            else
            {
                response.StatusCode = 404;
                await LocalHttpServer.Write(response, "{}");
            }
        });
        await AllowAsync(server);

        var criar = HttpStep("criar", "Post", "{base}/jobs",
            links: [new { to = "consultar", condition = StatusIs("201") }, new { to = "alerta", condition = new { kind = "Otherwise" } }],
            body: new { kind = "Json", text = """{"tema":"{tema}"}""" },
            headers: [new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" }]);
        var consultar = HttpStep("consultar", "Get", "{base}/jobs/{etapas.criar.corpo.id}");
        var alerta = HttpStep("alerta", "Get", "{base}/alerta");
        var id = await ActivateAsync([criar, consultar, alerta],
            [new { name = "base", defaultValue = server.Url }, new { name = "tema", defaultValue = "metas" }]);

        var runId = await RunToEndAsync(id);
        var run = await _kit.GetRunAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["criar", "consultar"], run.Steps.Select(s => s.StepKey));
        Assert.Equal(["POST /jobs", "GET /jobs/42"], server.Requests.Select(r => $"{r.Method} {r.Path}"));
        Assert.Equal("""{"tema":"metas"}""", server.Requests[0].Body);
        Assert.Equal("Bearer " + Secret, server.Requests[0].Headers["Authorization"]);

        // Nada do Claude: nenhuma chamada, nenhum modelo ou consumo registrado nas etapas.
        Assert.Empty(_claude.Invocations);
        Assert.All(run.Steps, s =>
        {
            Assert.Null(s.Details?.EffectiveModel);
            Assert.Null(s.Details?.Usage);
        });

        // O retorno guarda status, cabeçalhos e duração; o corpo só onde alguém o usa, e nunca o segredo que o servidor ecoou.
        var first = JsonDocument.Parse(run.Steps[0].Output!.FieldsJson).RootElement;
        Assert.Equal(201, first.GetProperty("status").GetInt32());
        Assert.Equal("42", first.GetProperty("corpo").GetProperty("id").GetString());
        Assert.Equal("Bearer ••••", first.GetProperty("corpo").GetProperty("eco").GetString());
        var second = JsonDocument.Parse(run.Steps[1].Output!.FieldsJson).RootElement;
        Assert.False(second.TryGetProperty("corpo", out _));

        var log = await Client.GetStringAsync($"/api/v1/runs/{runId}/log");
        Assert.DoesNotContain(Secret, log);
        Assert.Contains("http-request", log);
        Assert.Contains("http-response", log);
    }

    [Fact]
    public async Task A_status_outside_the_branch_condition_takes_the_otherwise_path()
    {
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.StatusCode = request.Path == "/jobs" ? 200 : 204;
            response.ContentType = "application/json";
            await LocalHttpServer.Write(response, "{}");
        });
        await AllowAsync(server);
        var criar = HttpStep("criar", "Post", "{base}/jobs",
            links: [new { to = "consultar", condition = StatusIs("201") }, new { to = "alerta", condition = new { kind = "Otherwise" } }],
            body: new { kind = "Json", text = "{}" });
        var id = await ActivateAsync([criar, HttpStep("consultar", "Get", "{base}/consulta"), HttpStep("alerta", "Get", "{base}/alerta")],
            [new { name = "base", defaultValue = server.Url }]);

        var run = await _kit.GetRunAsync(await RunToEndAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["criar", "alerta"], run.Steps.Select(s => s.StepKey));
    }

    [Fact]
    public async Task A_refused_status_fails_the_run_and_a_503_on_post_is_not_repeated()
    {
        using var server = LocalHttpServer.Json(503, """{"erro":"fora do ar"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([HttpStep("criar", "Post", "{base}/jobs", body: new { kind = "Json", text = "{}" })],
            [new { name = "base", defaultValue = server.Url }]);

        var run = await _kit.GetRunAsync(await RunToEndAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Single(server.Requests);
        Assert.Equal(StepRunState.Failed, Assert.Single(run.Steps).State);
        Assert.Contains("não é repetida", run.Reason);
    }

    [Fact]
    public async Task A_blocked_destination_fails_the_run_with_a_configuration_error_and_sends_nothing()
    {
        using var server = LocalHttpServer.Json(200, "{}");     // não está na allowlist
        var id = await ActivateAsync([HttpStep("criar", "Get", "{base}/x")], [new { name = "base", defaultValue = server.Url }]);

        var run = await _kit.GetRunAsync(await RunToEndAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(FailureKind.Configuration, run.Steps.Single().Failure!.Kind);
        Assert.Contains("não é permitido", run.Reason);
        Assert.Empty(server.Requests);
    }

    // ---------- 6.2 repetição por item com falha parcial

    [Fact]
    public async Task A_per_item_http_step_with_one_failing_item_ends_as_completed_with_failures()
    {
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Path == "/lista")
            {
                await LocalHttpServer.Write(response, """{"itens":["a","b","c"]}""");
                return;
            }

            response.StatusCode = request.Path == "/processar/b" ? 500 : 200;
            await LocalHttpServer.Write(response, "{}");
        });
        await AllowAsync(server);
        var listar = HttpStep("listar", "Get", "{base}/lista", links: [new { to = "processar" }],
            returnFields: [new { name = "itens", type = "TextList" }]);
        var processar = HttpStep("processar", "Post", "{base}/processar/{item}", body: new { kind = "Json", text = "{}" });
        processar["repeat"] = new { sourceStepKey = "listar", field = "itens" };
        var id = await ActivateAsync([listar, processar], [new { name = "base", defaultValue = server.Url }]);

        var runId = await RunToEndAsync(id);
        var run = await _kit.GetRunAsync(runId);

        Assert.Equal(RunState.CompletedWithFailures, run.State);
        Assert.Equal(["a", "b", "c"], run.Items.Select(i => i.Value));
        Assert.Equal([ItemRunState.Succeeded, ItemRunState.Failed, ItemRunState.Succeeded], run.Items.Select(i => i.State));
        Assert.Contains("500", run.Items[1].FailureMessage);
        Assert.Equal(["/lista", "/processar/a", "/processar/b", "/processar/c"], server.Requests.Select(r => r.Path));
        Assert.Empty(_claude.Invocations);
    }

    // ---------- 6.3 só HTTP, sem Claude Code

    /// <summary>Uma instância cujo "claude" é um binário que não existe (como numa máquina sem o Claude Code), com o pipeline real.</summary>
    private static async Task<(NoctuaWebApplicationFactory Factory, HttpClient Client)> WithoutClaudeAsync()
    {
        var factory = new NoctuaWebApplicationFactory();
        var client = await factory.CreateAuthenticatedClientAsync();
        return (factory, client);
    }

    private static async Task<Guid> CreateAsync(HttpClient client, object[] steps, object[]? variables = null)
    {
        var board = await ReadAsync(await client.PostAsJsonAsync("/api/v1/boards", new { name = "Quadro" + Guid.NewGuid().ToString("N")[..4], columns = new[] { "Revisar" } }));
        var response = await client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Sem Claude " + Guid.NewGuid().ToString("N")[..6], steps, variables,
            triggers = new object[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = board.GetProperty("id").GetGuid() }
        });
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task An_http_only_automation_activates_and_runs_without_claude_code_ready()
    {
        var (factory, client) = await WithoutClaudeAsync();
        using var _ = factory;
        var status = await ReadAsync(await client.GetAsync("/api/v1/instance/status"));
        Assert.False(status.GetProperty("claudeCode").GetProperty("ready").GetBoolean());
        using var server = LocalHttpServer.Json(200, """{"ok":true}""");
        (await client.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = new[] { $"127.0.0.1:{server.Port}" } })).EnsureSuccessStatusCode();

        var id = await CreateAsync(client, [HttpStep("ping", "Get", "{base}/ping")], [new { name = "base", defaultValue = server.Url }]);
        var activated = await client.PostAsync($"/api/v1/automations/{id}/activate", null);
        Assert.True(activated.IsSuccessStatusCode, await activated.Content.ReadAsStringAsync());

        using var scope = factory.Services.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<MediatR.IMediator>();
        var run = (await mediator.Send(new RunNowCommand(id, new RunAutomationRequest(null)))).Value;
        for (var guard = 0; guard < 20; guard++)
        {
            var advanced = await mediator.Send(new ExtendFile.Noctua.Application.Modules.Execution.Commands.AdvanceRun.AdvanceRunCommand(run.Id));
            Assert.False(advanced.IsError, advanced.IsError ? advanced.FirstError.Description : "");
            var current = (await mediator.Send(new ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRun.GetRunQuery(run.Id))).Value;
            if (current.State.IsFinal())
            {
                Assert.Equal(RunState.Completed, current.State);
                Assert.Single(server.Requests);
                return;
            }
        }

        Assert.Fail("A execução não terminou.");
    }

    [Fact]
    public async Task A_mixed_automation_is_refused_without_claude_code_naming_the_step_that_needs_it()
    {
        var (factory, client) = await WithoutClaudeAsync();
        using var _ = factory;
        var id = await CreateAsync(client,
            [HttpStep("ping", "Get", "https://api.exemplo.com/ping", links: [new { to = "pesquisa" }]), Step("pesquisa", type: "WebResearch")]);

        var activate = await client.PostAsync($"/api/v1/automations/{id}/activate", null);

        Assert.Equal(HttpStatusCode.BadRequest, activate.StatusCode);
        Assert.Contains("claude", (await activate.Content.ReadAsStringAsync()).ToLowerInvariant());
    }

    [Fact]
    public async Task A_secret_used_by_an_active_http_step_cannot_be_deleted()
    {
        await SecretAsync();
        var step = HttpStep("ping", "Get", "https://api.exemplo.com/ping", headers: [new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" }]);
        var id = await ActivateAsync([step]);

        var delete = await Client.DeleteAsync("/api/v1/secrets/API_TOKEN");

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        Assert.Contains((await _kit.GetAutomationAsync(id)).GetProperty("definition").GetProperty("name").GetString()!, await delete.Content.ReadAsStringAsync());
    }
}
