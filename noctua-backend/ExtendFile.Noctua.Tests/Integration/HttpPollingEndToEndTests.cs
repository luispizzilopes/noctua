using Microsoft.AspNetCore.SignalR.Client;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RecoverInterruptedRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumePoll;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// A etapa de polling ponta a ponta: pipeline real, SQLite real, cliente HTTP real contra um servidor local em porta efêmera e
/// um executor do Claude que registra qualquer chamada. O tempo é do <c>FakeClock</c>; nada vai à internet (RN-H16 a RN-H28).
/// </summary>
public class HttpPollingEndToEndTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;
    private RunEngineKit? _restarted;
    private readonly ScriptedClaudeRunner _claude = new();
    private HttpClient Client => _kit.Client;

    public async Task InitializeAsync()
    {
        _kit = await CreatePipelineAsync(new PipelineOptions { Runner = _claude });
        await _kit.SetLimitsAsync();
    }

    public Task DisposeAsync()
    {
        _restarted?.Dispose();
        _kit.Dispose();
        return Task.CompletedTask;
    }

    // ---------- montagem

    private async Task AllowAsync(params LocalHttpServer[] servers)
        => (await Client.PutAsJsonAsync("/api/v1/settings/http-hosts", new { hosts = servers.Select(s => $"127.0.0.1:{s.Port}").ToArray() })).EnsureSuccessStatusCode();

    private static object Get(string url) => new { method = "Get", url, headers = Array.Empty<object>(), query = Array.Empty<object>() };

    private static object Field(string field, string value) => new { kind = "Field", field, @operator = "Equals", value };

    private static Dictionary<string, object?> PollingStep(
        string key, object poll, object? initial = null, object[]? success = null, object[]? failure = null, object[]? links = null,
        int interval = 30, string backoff = "Fixed", int deadline = 60, int maxAttempts = 200, int maxFailures = 5, string onExpire = "Expire",
        object[]? returnFields = null)
    {
        var step = Step(key, instruction: "", type: "HttpPolling");
        step["polling"] = new
        {
            initial, poll, success = success ?? [Field("corpo.status", "done")], failure = failure ?? [],
            intervalSeconds = interval, backoff, deadlineMinutes = deadline, maxAttempts, maxConsecutiveFailures = maxFailures, onExpire
        };
        step["returnFields"] = returnFields;
        step["links"] = links;
        return step;
    }

    private async Task<Guid> ActivateAsync(object[] steps, string baseUrl)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Relatório " + Guid.NewGuid().ToString("N")[..6],
            steps,
            variables = new object[] { new { name = "base", defaultValue = baseUrl } },
            triggers = new object[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = await _kit.CreateBoardAsync() }
        });
        var created = await ReadAsync(response);
        Assert.True(response.IsSuccessStatusCode, created.ToString());
        var id = created.GetProperty("id").GetGuid();
        var activated = await Client.PostAsync($"/api/v1/automations/{id}/activate", null);
        Assert.True(activated.IsSuccessStatusCode, await activated.Content.ReadAsStringAsync());
        return id;
    }

    private async Task<Guid> StartAsync(Guid automationId, RunEngineKit? kit = null)
    {
        kit ??= _kit;
        kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var created = await kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(created.IsError, created.IsError ? created.FirstError.Description : "");
        return created.Value.Id;
    }

    /// <summary>Uma passagem: avança a execução se está na fila; se está esperando a consulta, passa o tempo e deixa o job devolvê-la à fila.</summary>
    private async Task<RunResponse> StepOnceAsync(Guid runId, RunEngineKit? kit = null, int waitSeconds = 31)
    {
        kit ??= _kit;
        var run = await kit.GetRunAsync(runId);
        if (run.State == RunState.Waiting)
        {
            kit.Clock.Advance(TimeSpan.FromSeconds(waitSeconds));
            await kit.SendAsync(new ResumeDuePollsCommand());
            run = await kit.GetRunAsync(runId);
        }

        return run.State == RunState.Queued ? await kit.AdvanceAsync(runId) : run;
    }

    private async Task<RunResponse> RunToEndAsync(Guid runId, RunEngineKit? kit = null, int maxPasses = 40)
    {
        for (var pass = 0; pass < maxPasses; pass++)
        {
            var run = await StepOnceAsync(runId, kit);
            if (run.State is not (RunState.Queued or RunState.Running or RunState.Waiting))
                return run;
        }

        throw new InvalidOperationException("A execução não terminou.");
    }

    private static JsonElement Fields(StepRunResponse step) => JsonDocument.Parse(step.Output!.FieldsJson).RootElement;

    // ---------- 6.1 ponta a ponta

    [Fact]
    public async Task Initial_returns_an_id_the_poll_uses_it_and_the_next_step_reads_the_result_of_the_fourth_poll()
    {
        var polls = 0;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request is { Method: "POST", Path: "/jobs" })
            {
                response.StatusCode = 202;
                await LocalHttpServer.Write(response, """{"id":"abc"}""");
            }
            else if (request.Path == "/jobs/abc")
            {
                var done = Interlocked.Increment(ref polls) >= 4;
                await LocalHttpServer.Write(response, done ? """{"status":"done","url":"https://x/r.pdf"}""" : """{"status":"running"}""");
            }
            else if (request.Path == "/baixar")
            {
                await LocalHttpServer.Write(response, "{}");
            }
            else
            {
                response.StatusCode = 404;
                await LocalHttpServer.Write(response, "{}");
            }
        });
        await AllowAsync(server);

        var espera = PollingStep("espera",
            poll: Get("{base}/jobs/{requisicao.corpo.id}"),
            initial: new { method = "Post", url = "{base}/jobs", headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = "{}" }, acceptedStatuses = new[] { 202 } },
            links: [new { to = "usar" }]);
        var usar = Step("usar", instruction: "", type: "Http");
        usar["http"] = new { method = "Get", url = "{base}/baixar?arquivo={etapas.espera.corpo.url}", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        var id = await ActivateAsync([espera, usar], server.Url);

        var runId = await StartAsync(id);
        var first = await _kit.AdvanceAsync(runId);

        // A inicial foi enviada e a execução espera a primeira consulta, sem ocupar vaga.
        Assert.Equal(RunState.Waiting, first.State);
        Assert.Equal(WaitReason.Polling, first.WaitReason);
        Assert.Equal(["POST /jobs"], server.Requests.Select(r => $"{r.Method} {r.Path}"));
        Assert.Equal(1, (await Client.GetFromJsonAsync<JsonElement>("/api/v1/runs/queue")).GetProperty("waiting").GetInt32());

        var run = await RunToEndAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["POST /jobs", "GET /jobs/abc", "GET /jobs/abc", "GET /jobs/abc", "GET /jobs/abc", "GET /baixar"],
            server.Requests.Select(r => $"{r.Method} {r.Path}"));
        Assert.Contains("r.pdf", server.Requests[^1].Query);

        var step = run.Steps.Single(s => s.StepKey == "espera");
        Assert.Equal(StepRunState.Succeeded, step.State);
        Assert.Equal(1, step.Attempt);                       // consultas não são novas tentativas (RN-H22)
        var fields = Fields(step);
        Assert.Equal(4, fields.GetProperty("consultas").GetInt32());
        Assert.False(fields.GetProperty("sem_resposta").GetBoolean());
        Assert.Equal(200, fields.GetProperty("status").GetInt32());
        Assert.Equal("done", fields.GetProperty("corpo").GetProperty("status").GetString());
        Assert.False(fields.TryGetProperty("requisicao", out _));   // a resposta inicial não faz parte do retorno (RN-H17)

        Assert.Equal([1, 2, 3, 4], run.PollAttempts!.Select(a => a.Number));
        Assert.Equal(PollAttemptResult.Success, run.PollAttempts!.Last().Result);
        Assert.All(run.PollAttempts!.Take(3), a => Assert.Equal(PollAttemptResult.NoDecision, a.Result));
        Assert.Empty(_claude.Invocations);                   // nunca o Claude real nem a internet
    }

    [Fact]
    public async Task Without_an_initial_request_the_first_poll_goes_out_right_away()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"done"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);

        var run = await _kit.AdvanceAsync(await StartAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        Assert.Single(server.Requests);
        Assert.Equal(1, Fields(run.Steps.Single()).GetProperty("consultas").GetInt32());
    }

    // ---------- 3.2 condições e falhas

    [Fact]
    public async Task A_failure_condition_fails_the_step_with_the_masked_body_and_no_retry()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"failed","erro":"sem cota"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"), failure: [Field("corpo.status", "failed")])], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        var step = Assert.Single(run.Steps);
        Assert.Contains("Condição de falha atendida", step.Failure!.Message);
        Assert.Contains("sem cota", step.Failure.Message);
        Assert.Equal(PollAttemptResult.Failure, Assert.Single(run.PollAttempts!).Result);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task A_404_on_the_poll_fails_right_away_as_a_configuration_error()
    {
        using var server = LocalHttpServer.Json(404, "{}");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(FailureKind.Configuration, run.Steps.Single().Failure!.Kind);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task A_rejected_initial_request_fails_the_step_and_no_poll_is_sent()
    {
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.StatusCode = request.Method == "POST" ? 403 : 200;
            response.ContentType = "application/json";
            await LocalHttpServer.Write(response, "{}");
        });
        await AllowAsync(server);
        var initial = new { method = "Post", url = "{base}/jobs", headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = "{}" } };
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"), initial)], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(["POST /jobs"], server.Requests.Select(r => $"{r.Method} {r.Path}"));
    }

    // ---------- 3.4 falhas consecutivas

    [Fact]
    public async Task Intermittent_5xx_within_the_limit_is_tolerated_and_resets_the_count()
    {
        var calls = 0;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            var n = Interlocked.Increment(ref calls);
            response.ContentType = "application/json";
            response.StatusCode = n <= 2 ? 503 : 200;
            await LocalHttpServer.Write(response, n <= 2 ? "{}" : n == 3 ? """{"status":"running"}""" : """{"status":"done"}""");
        });
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(4, server.Requests.Count);
        Assert.Equal(1, run.Steps.Single().Attempt);
        Assert.Equal([PollAttemptResult.Error, PollAttemptResult.Error, PollAttemptResult.NoDecision, PollAttemptResult.Success],
            run.PollAttempts!.Select(a => a.Result));
    }

    [Fact]
    public async Task Five_consecutive_failures_fail_the_step_for_good_without_resending_the_initial_request()
    {
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            response.StatusCode = request.Method == "POST" ? 202 : 500;
            await LocalHttpServer.Write(response, """{"id":"1"}""");
        });
        await AllowAsync(server);
        var initial = new { method = "Post", url = "{base}/jobs", headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = "{}" }, acceptedStatuses = new[] { 202 } };
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status/{requisicao.corpo.id}"), initial)], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Contains("5 falhas consecutivas", run.Steps.Single().Failure!.Message);
        Assert.Single(run.Steps);                                         // sem nova tentativa da etapa (RN-E06)
        Assert.Equal(1, server.Requests.Count(r => r.Method == "POST"));  // a inicial nunca é reenviada
        Assert.Equal(5, server.Requests.Count(r => r.Method == "GET"));
    }

    [Fact]
    public async Task Retry_after_pushes_the_next_poll_past_the_requested_wait()
    {
        var calls = 0;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (Interlocked.Increment(ref calls) == 1)
            {
                response.StatusCode = 429;
                response.Headers["Retry-After"] = "120";
            }

            await LocalHttpServer.Write(response, """{"status":"done"}""");
        });
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);

        var waiting = await _kit.AdvanceAsync(await StartAsync(id));

        Assert.Equal(RunState.Waiting, waiting.State);
        Assert.True(waiting.ResumeAtUtc >= _kit.Clock.UtcNow.AddSeconds(119));
    }

    // ---------- 3.3 prazo e máximo de consultas

    [Fact]
    public async Task The_deadline_expires_the_run_with_the_number_of_polls_made()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"), deadline: 1)], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Expired, run.State);
        Assert.Contains("prazo da espera esgotado", run.Reason!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("consulta", run.Reason!);
        Assert.Equal(StepRunState.Failed, run.Steps.Single().State);
    }

    [Fact]
    public async Task The_maximum_number_of_polls_can_continue_with_no_answer()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var depois = Step("depois", instruction: "", type: "Http");
        depois["http"] = new { method = "Get", url = "{base}/fim", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"), maxAttempts: 3, onExpire: "Continue", links: [new { to = "depois" }]), depois], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        var fields = Fields(run.Steps.Single(s => s.StepKey == "espera"));
        Assert.True(fields.GetProperty("sem_resposta").GetBoolean());
        Assert.Equal(3, fields.GetProperty("consultas").GetInt32());
        Assert.Equal(3, server.Requests.Count(r => r.Path == "/status"));
        Assert.Contains(server.Requests, r => r.Path == "/fim");
    }

    // ---------- 3.5 tempo máximo por consulta

    [Fact]
    public async Task The_step_maximum_time_applies_to_each_poll_and_the_deadline_to_the_whole()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var step = PollingStep("espera", Get("{base}/status"), deadline: 120);
        step["maxDurationMinutes"] = 30;
        var id = await ActivateAsync([step], server.Url);

        var runId = await StartAsync(id);
        var waiting = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Waiting, waiting.State);

        // Uma hora depois (mais que o tempo máximo da etapa) a espera segue viva: o prazo é o do polling.
        _kit.Clock.Advance(TimeSpan.FromMinutes(61));
        await _kit.SendAsync(new ResumeDuePollsCommand());
        var again = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Waiting, again.State);
        Assert.Equal(StepRunState.Running, again.Steps.Single().State);
    }

    // ---------- 3.6 consultar agora

    [Fact]
    public async Task Poll_now_is_refused_right_after_a_poll_and_allowed_later_and_is_recorded_as_manual()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);
        var runId = await StartAsync(id);
        var waiting = await _kit.AdvanceAsync(runId);
        var stepRunId = waiting.Steps.Single().Id;

        var tooSoon = await Client.PostAsync($"/api/v1/runs/{runId}/steps/{stepRunId}/poll-now", null);
        Assert.Equal(HttpStatusCode.Conflict, tooSoon.StatusCode);

        _kit.Clock.Advance(TimeSpan.FromSeconds(10));
        var ok = await Client.PostAsync($"/api/v1/runs/{runId}/steps/{stepRunId}/poll-now", null);
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));

        // Já foi devolvida à fila: outro pedido (o job, por exemplo) não gera uma segunda consulta.
        var second = await Client.PostAsync($"/api/v1/runs/{runId}/steps/{stepRunId}/poll-now", null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        var after = await _kit.AdvanceAsync(runId);
        var manual = after.PollAttempts!.Single(a => a.Manual);
        Assert.Equal(2, manual.Number);
        Assert.Equal("usuário local", manual.ManualBy);
        Assert.Equal(2, server.Requests.Count);
    }

    [Fact]
    public async Task The_job_and_the_user_resuming_at_once_produce_a_single_poll()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);
        var runId = await StartAsync(id);
        await _kit.AdvanceAsync(runId);
        _kit.Clock.Advance(TimeSpan.FromSeconds(31));

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(async () =>
        {
            try
            {
                var result = await _kit.SendAsync(new ResumePollCommand(runId, Manual: i % 2 == 0));
                return !result.IsError;
            }
            catch (Exception)
            {
                return false;   // conflito de versão que o comportamento de repetição não resolveu: a outra chamada venceu
            }
        })));

        Assert.Equal(1, results.Count(r => r));
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));
    }

    // ---------- 6.2 reinício

    [Fact]
    public async Task A_restart_with_a_pending_poll_resumes_the_polling_without_resending_the_initial_request()
    {
        var polls = 0;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Method == "POST")
                await LocalHttpServer.Write(response, """{"id":"7"}""");
            else
                await LocalHttpServer.Write(response, Interlocked.Increment(ref polls) >= 2 ? """{"status":"done"}""" : """{"status":"running"}""");
        });
        await AllowAsync(server);
        var initial = new { method = "Post", url = "{base}/jobs", headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = "{}" } };
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status/{requisicao.corpo.id}"), initial)], server.Url);
        var runId = await StartAsync(id);
        await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(runId));

        _restarted = await RestartAsync(_kit, recovery: true, pipeline: new PipelineOptions { Runner = _claude });
        _restarted.Clock.Advance(_kit.Clock.UtcNow - _restarted.Clock.UtcNow + TimeSpan.FromMinutes(5));   // a próxima consulta já venceu quando a instância sobe

        var run = await RunToEndAsync(runId, _restarted);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(1, server.Requests.Count(r => r.Method == "POST"));
        Assert.Equal(2, server.Requests.Count(r => r.Method == "GET"));
    }

    [Fact]
    public async Task A_restart_during_a_poll_counts_one_consecutive_failure_and_schedules_the_next()
    {
        var gate = new TaskCompletionSource();
        var first = true;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Method == "POST")
            {
                await LocalHttpServer.Write(response, """{"id":"7"}""");
                return;
            }

            if (first)
            {
                first = false;
                await gate.Task;   // a primeira consulta fica pendurada até o "reinício"
            }

            await LocalHttpServer.Write(response, """{"status":"done"}""");
        });
        await AllowAsync(server);
        var initial = new { method = "Post", url = "{base}/jobs", headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = "{}" } };
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status/{requisicao.corpo.id}"), initial)], server.Url);
        var runId = await StartAsync(id);
        await _kit.AdvanceAsync(runId);
        _kit.Clock.Advance(TimeSpan.FromSeconds(31));
        await _kit.SendAsync(new ResumeDuePollsCommand());
        var advancing = Task.Run(() => _kit.AdvanceAsync(runId));
        for (var i = 0; i < 100 && server.Requests.Count < 2; i++)
            await Task.Delay(50);
        Assert.Equal(RunState.Running, await _kit.StateOfAsync(runId));

        _restarted = await RestartAsync(_kit, recovery: true, pipeline: new PipelineOptions { Runner = _claude });

        var recovered = await _restarted.GetRunAsync(runId);
        Assert.Equal(RunState.Waiting, recovered.State);
        Assert.Equal(WaitReason.Polling, recovered.WaitReason);
        Assert.Equal(1, recovered.Steps.Single().Poll!.ConsecutiveFailures);
        Assert.Equal(PollAttemptResult.Error, recovered.PollAttempts!.Single().Result);
        Assert.Contains("Interrompida", recovered.PollAttempts!.Single().Summary);

        gate.SetResult();
        try { await advancing; } catch (Exception) { /* a primeira aplicação já foi superada */ }

        var run = await RunToEndAsync(runId, _restarted);
        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(1, server.Requests.Count(r => r.Method == "POST"));
    }

    // ---------- 6.3 SSRF no meio do polling

    [Fact]
    public async Task A_poll_url_that_moves_to_a_blocked_host_mid_polling_fails_as_a_configuration_error()
    {
        using var blocked = LocalHttpServer.Json(200, """{"status":"done"}""");
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Method == "POST")
                await LocalHttpServer.Write(response, $$"""{"proximo":"{{blocked.Url}}/status"}""");
            else
                await LocalHttpServer.Write(response, """{"status":"running"}""");
        });
        await AllowAsync(server);   // só o primeiro host está liberado
        var initial = new { method = "Post", url = "{base}/jobs", headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = "{}" } };
        var id = await ActivateAsync([PollingStep("espera", Get("{requisicao.corpo.proximo}"), initial)], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Equal(FailureKind.Configuration, run.Steps.Single().Failure!.Kind);
        Assert.Empty(blocked.Requests);
        Assert.Equal(["POST"], server.Requests.Select(r => r.Method));
    }

    // ---------- 3.9 cancelamento

    [Fact]
    public async Task Cancelling_a_waiting_run_stops_the_polling()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);
        var runId = await StartAsync(id);
        await _kit.AdvanceAsync(runId);

        var cancelled = await Client.PostAsync($"/api/v1/runs/{runId}/cancel", null);
        Assert.True(cancelled.IsSuccessStatusCode);
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        await _kit.SendAsync(new ResumeDuePollsCommand());

        Assert.Equal(RunState.Cancelled, await _kit.StateOfAsync(runId));
        Assert.Single(server.Requests);
    }

    // ---------- 3.11 repetição por item

    [Fact]
    public async Task Each_item_of_a_repetition_polls_in_sequence_with_its_own_wait_and_history()
    {
        var counts = new Dictionary<string, int>();
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Path == "/lista")
            {
                await LocalHttpServer.Write(response, """{"ids":["a","b","c"]}""");
                return;
            }

            var item = request.Path.TrimStart('/').Replace("jobs/", "");
            int n;
            lock (counts)
                n = counts[item] = counts.GetValueOrDefault(item) + 1;
            var needed = item switch { "a" => 2, "b" => 5, _ => 1 };
            await LocalHttpServer.Write(response, n >= needed ? """{"status":"done"}""" : """{"status":"running"}""");
        });
        await AllowAsync(server);

        var lista = Step("lista", instruction: "", type: "Http");
        lista["http"] = new { method = "Get", url = "{base}/lista", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        lista["returnFields"] = new object[] { new { name = "ids", type = "TextList" } };
        lista["links"] = new object[] { new { to = "espera" } };
        var espera = PollingStep("espera", Get("{base}/jobs/{item}"));
        espera["repeat"] = new { sourceStepKey = "lista", field = "ids" };
        var id = await ActivateAsync([lista, espera], server.Url);

        var run = await RunToEndAsync(await StartAsync(id), maxPasses: 80);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(new Dictionary<string, int> { ["a"] = 2, ["b"] = 5, ["c"] = 1 }, counts);
        var polled = run.Steps.Where(s => s.StepKey == "espera").OrderBy(s => s.ItemIndex).ToList();
        Assert.Equal([0, 1, 2], polled.Select(s => s.ItemIndex));
        Assert.Equal([2, 5, 1], polled.Select(s => Fields(s).GetProperty("consultas").GetInt32()));
        // O item seguinte só começa depois de o anterior concluir: as consultas chegam em bloco, na ordem.
        Assert.Equal(["a", "a", "b", "b", "b", "b", "b", "c"],
            server.Requests.Where(r => r.Path.StartsWith("/jobs/")).Select(r => r.Path[6..]));
        // Cada item guarda as próprias consultas.
        Assert.Equal(polled.Select(s => s.Id).Order().ToList(), run.PollAttempts!.Select(a => a.StepRunId).Distinct().Order().ToList());
        Assert.Equal(8, run.PollAttempts!.Count);
    }

    [Fact]
    public async Task A_failing_item_does_not_stop_the_others_and_the_run_finishes_with_failures()
    {
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Path == "/lista")
                await LocalHttpServer.Write(response, """{"ids":["a","b","c"]}""");
            else
                await LocalHttpServer.Write(response, request.Path.EndsWith("/b") ? """{"status":"failed"}""" : """{"status":"done"}""");
        });
        await AllowAsync(server);
        var lista = Step("lista", instruction: "", type: "Http");
        lista["http"] = new { method = "Get", url = "{base}/lista", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        lista["returnFields"] = new object[] { new { name = "ids", type = "TextList" } };
        lista["links"] = new object[] { new { to = "espera" } };
        var espera = PollingStep("espera", Get("{base}/jobs/{item}"), failure: [Field("corpo.status", "failed")]);
        espera["repeat"] = new { sourceStepKey = "lista", field = "ids" };
        var id = await ActivateAsync([lista, espera], server.Url);

        var run = await RunToEndAsync(await StartAsync(id), maxPasses: 80);

        Assert.Equal(RunState.CompletedWithFailures, run.State);
        Assert.Equal(3, run.Steps.Count(s => s.StepKey == "espera"));
    }

    // ---------- 3.13 tempo real

    [Fact]
    public async Task Each_poll_is_pushed_to_the_hub_after_the_commit()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);
        await using var hub = HubClient.Build(_kit.Factory, _kit.Token);
        var received = new TaskCompletionSource<JsonElement>();
        hub.On<JsonElement>("poll-attempt", payload => received.TrySetResult(payload));
        await hub.StartAsync();

        var runId = await StartAsync(id);
        await _kit.AdvanceAsync(runId);

        var payload = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(runId, payload.GetProperty("runId").GetGuid());
        Assert.Equal("espera", payload.GetProperty("stepKey").GetString());
        Assert.Equal(1, payload.GetProperty("number").GetInt32());
        Assert.Equal("NoDecision", payload.GetProperty("result").GetString());
        Assert.NotEqual(JsonValueKind.Null, payload.GetProperty("nextPollAtUtc").ValueKind);
    }

    // ---------- 4.3 retenção

    [Fact]
    public async Task Retention_deletes_the_poll_history_with_the_logs_and_keeps_the_counter()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"done"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);
        var runId = await StartAsync(id);
        var done = await _kit.AdvanceAsync(runId);
        Assert.Single(done.PollAttempts!);

        _kit.Clock.Advance(TimeSpan.FromDays(91));
        await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.DataRetention.CleanupRetentionCommand());

        var purged = await _kit.GetRunAsync(runId);
        Assert.Empty(purged.PollAttempts!);
        Assert.Equal(1, Fields(purged.Steps.Single()).GetProperty("consultas").GetInt32());
        Assert.Equal(1, purged.Steps.Single().Poll!.Attempts);
    }

    // ---------- 3.12 exportação e importação

    [Fact]
    public async Task Export_and_import_round_trip_the_definition_without_history_or_secret_values()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"done"}""");
        await AllowAsync(server);
        (await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "API_TOKEN", value = "segredo-do-polling-9Qx" })).EnsureSuccessStatusCode();
        var poll = new { method = "Get", url = "{base}/status", headers = new object[] { new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" } }, query = Array.Empty<object>() };
        var id = await ActivateAsync([PollingStep("espera", poll, failure: [Field("corpo.status", "failed")], interval: 15, backoff: "Exponential", deadline: 90, maxAttempts: 40, maxFailures: 3, onExpire: "Continue")], server.Url);
        await _kit.AdvanceAsync(await StartAsync(id));

        var exported = await Client.PostAsJsonAsync("/api/v1/portability/export", new { automationIds = new[] { id } });
        Assert.True(exported.IsSuccessStatusCode, await exported.Content.ReadAsStringAsync());
        var bytes = await exported.Content.ReadAsByteArrayAsync();
        var text = System.Text.Encoding.UTF8.GetString(bytes);

        Assert.DoesNotContain("segredo-do-polling-9Qx", text);
        Assert.Contains("{segredos.API_TOKEN}", text);
        Assert.DoesNotContain("pollAttempts", text, StringComparison.OrdinalIgnoreCase);
        var step = JsonDocument.Parse(bytes).RootElement.GetProperty("automations")[0].GetProperty("definition").GetProperty("steps")[0];
        var polling = step.GetProperty("polling");
        Assert.Equal(15, polling.GetProperty("intervalSeconds").GetInt32());
        Assert.Equal(90, polling.GetProperty("deadlineMinutes").GetInt32());
        Assert.Equal(40, polling.GetProperty("maxAttempts").GetInt32());
        Assert.Equal(3, polling.GetProperty("maxConsecutiveFailures").GetInt32());
        Assert.Equal("Exponential", polling.GetProperty("backoff").GetString());
        Assert.Equal("Continue", polling.GetProperty("onExpire").GetString());
        Assert.Equal(1, polling.GetProperty("failure").GetArrayLength());
    }

    // ---------- 3.7 mascaramento do histórico

    [Fact]
    public async Task A_secret_echoed_by_the_server_is_masked_in_the_history_and_the_log()
    {
        const string secret = "segredo-ecoado-4Tz";
        (await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "API_TOKEN", value = secret })).EnsureSuccessStatusCode();
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            await LocalHttpServer.Write(response, $$"""{"status":"running","eco":"{{request.Headers["Authorization"]}}"}""");
        });
        await AllowAsync(server);
        var poll = new { method = "Get", url = "{base}/status", headers = new object[] { new { name = "Authorization", value = "Bearer {segredos.API_TOKEN}" } }, query = Array.Empty<object>() };
        var id = await ActivateAsync([PollingStep("espera", poll)], server.Url);
        var runId = await StartAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        var attempt = Assert.Single(run.PollAttempts!);
        Assert.DoesNotContain(secret, attempt.Summary);
        Assert.Contains("••••", attempt.Summary);
        Assert.DoesNotContain(secret, await Client.GetStringAsync($"/api/v1/runs/{runId}/log"));
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(run));
    }

    // ---------- 3.10 retorno validado

    [Fact]
    public async Task A_declared_field_missing_in_the_successful_response_fails_with_the_path()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"done"}""");
        await AllowAsync(server);
        var step = PollingStep("espera", Get("{base}/status"), success: [Field("status", "200")], returnFields: [new { name = "url", type = "Text" }]);
        var id = await ActivateAsync([step], server.Url);

        var run = await RunToEndAsync(await StartAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        Assert.Contains("corpo.url", run.Steps.Single().Failure!.Message);
        Assert.Contains("Retorno inválido", run.Steps.Single().Failure!.Message);
    }

    // ---------- 3.9 pausa e reexecução

    [Fact]
    public async Task Pausing_the_automation_keeps_the_waiting_poll()
    {
        using var server = LocalHttpServer.Json(200, """{"status":"running"}""");
        await AllowAsync(server);
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);
        var runId = await StartAsync(id);
        await _kit.AdvanceAsync(runId);

        (await Client.PostAsync($"/api/v1/automations/{id}/pause", null)).EnsureSuccessStatusCode();

        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Waiting, run.State);
        Assert.Equal(WaitReason.Polling, run.WaitReason);
    }

    [Fact]
    public async Task Rerunning_from_the_polling_step_warns_resends_the_initial_request_and_polls_from_scratch()
    {
        var polls = 0;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Method == "POST")
                await LocalHttpServer.Write(response, """{"id":"7"}""");
            else
                await LocalHttpServer.Write(response, Interlocked.Increment(ref polls) % 2 == 0 ? """{"status":"done"}""" : """{"status":"running"}""");
        });
        await AllowAsync(server);
        var initial = new { method = "Post", url = "{base}/jobs", headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = "{}" } };
        var id = await ActivateAsync([PollingStep("espera", Get("{base}/status/{requisicao.corpo.id}"), initial)], server.Url);
        var first = await RunToEndAsync(await StartAsync(id));
        Assert.Equal(RunState.Completed, first.State);

        var options = (await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Queries.GetResumeOptions.GetResumeOptionsQuery(first.Id))).Value;
        Assert.Contains("requisição inicial será enviada de novo", options.Steps.Single(o => o.StepKey == "espera").Warning);

        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        var resumed = (await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumeRun.ResumeRunCommand(
            first.Id, new ExtendFile.Noctua.Application.Modules.Execution.Requests.ResumeRequest("espera")))).Value;
        var second = await RunToEndAsync(resumed.Id);

        Assert.Equal(RunState.Completed, second.State);
        Assert.Equal(2, server.Requests.Count(r => r.Method == "POST"));
        Assert.Equal(2, Fields(second.Steps.Single(s => s.StepKey == "espera")).GetProperty("consultas").GetInt32());
        Assert.Equal([1, 2], second.PollAttempts!.Select(a => a.Number));
    }

    // ---------- 4.1 / 4.4 job de consultas e vaga de concorrência

    [Fact]
    public async Task While_a_poll_waits_its_slot_is_free_and_the_job_brings_it_back_to_the_queue_in_seconds()
    {
        _kit.Dispose();
        _kit = await CreatePipelineAsync(new PipelineOptions { Runner = _claude, Worker = true, PollDue = true });
        await _kit.SetLimitsAsync(maxConcurrentRuns: 1);

        var polls = 0;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.ContentType = "application/json";
            if (request.Path == "/status")
                await LocalHttpServer.Write(response, Interlocked.Increment(ref polls) >= 2 ? """{"status":"done"}""" : """{"status":"running"}""");
            else
                await LocalHttpServer.Write(response, "{}");
        });
        await AllowAsync(server);
        var waiting = await ActivateAsync([PollingStep("espera", Get("{base}/status"))], server.Url);
        var quick = Step("rapida", instruction: "", type: "Http");
        quick["http"] = new { method = "Get", url = "{base}/rapida", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        var other = await ActivateAsync([quick], server.Url);

        var pollingRun = await StartAsync(waiting);
        Assert.True(await ClaudeTestKit.WaitUntilAsync(() => _kit.StateOfAsync(pollingRun).Result == RunState.Waiting));

        // O limite é 1 e a execução de polling está esperando: a outra roda e termina sem esperar a consulta.
        var quickRun = await StartAsync(other);
        Assert.True(await ClaudeTestKit.WaitUntilAsync(() => _kit.StateOfAsync(quickRun).Result == RunState.Completed), "a vaga não foi liberada");
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(pollingRun));

        // O job (tique de 1 s no teste) devolve a consulta vencida à fila e o worker a executa.
        _kit.Clock.Advance(TimeSpan.FromSeconds(31));
        Assert.True(await ClaudeTestKit.WaitUntilAsync(() => _kit.StateOfAsync(pollingRun).Result == RunState.Completed, TimeSpan.FromSeconds(20)),
            "o job não retomou a consulta");
        Assert.Equal(2, server.Requests.Count(r => r.Path == "/status"));
    }

    [Fact]
    public async Task Without_waiting_polls_the_resume_command_does_nothing()
    {
        var resumed = await _kit.SendAsync(new ResumeDuePollsCommand());

        Assert.False(resumed.IsError);
        Assert.Equal(0, resumed.Value);
    }
}
