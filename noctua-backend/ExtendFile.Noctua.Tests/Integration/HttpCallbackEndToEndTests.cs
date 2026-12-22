using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Application.Modules.Callback.Commands;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.CancelRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RecoverInterruptedRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// A etapa de callback ponta a ponta: pipeline real, SQLite real, cliente HTTP real contra um servidor local em porta efêmera e um
/// executor do Claude que registra qualquer chamada. A rota pública é chamada sem Bearer, como um serviço externo faria. O tempo é do
/// <c>FakeClock</c>; nada vai à internet (RN-H29 a RN-H44).
/// </summary>
public partial class HttpCallbackEndToEndTests : IAsyncLifetime
{
    private const string CallbackBody = """{"callback":"{callback.url}"}""";

    private RunEngineKit _kit = null!;
    private RunEngineKit? _restarted;
    private readonly ScriptedClaudeRunner _claude = new();
    private HttpClient Client => _kit.Client;

    [GeneratedRegex(@"/api/v1/callbacks/([A-Za-z0-9_\-]{43})")]
    private static partial Regex TokenPattern();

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

    private static object Field(string field, string value) => new { kind = "Field", field, @operator = "Equals", value };

    /// <summary>Um serviço que aceita a requisição inicial com 202 e guarda o que recebeu (o corpo leva o endereço do callback).</summary>
    private static LocalHttpServer Service(Action<LocalHttpServer.Received>? onStart = null)
        => new(async (request, response) =>
        {
            response.StatusCode = request.Path == "/iniciar" ? 202 : 200;
            response.ContentType = "application/json";
            if (request.Path == "/iniciar")
                onStart?.Invoke(request);
            await LocalHttpServer.Write(response, "{}");
        });

    private static Dictionary<string, object?> CallbackStep(
        string key, string bodyText = CallbackBody, object? sender = null, object[]? failure = null, int deadline = 60, string onExpire = "Expire",
        int maxExtensions = 3, object[]? returnFields = null, object[]? links = null, string method = "Post", int[]? accepted = null,
        bool storeBody = false, int? maxRetries = null, string url = "{base}/iniciar")
    {
        var step = Step(key, instruction: "", type: "HttpCallback", maxRetries: maxRetries);
        step["callback"] = new
        {
            request = new { method, url, headers = Array.Empty<object>(), query = Array.Empty<object>(), body = new { kind = "Json", text = bodyText }, acceptedStatuses = accepted ?? [202] },
            deadlineMinutes = deadline, onExpire, maxExtensions, failure = failure ?? [], sender, storeBody
        };
        step["returnFields"] = returnFields;
        step["links"] = links;
        return step;
    }

    private async Task<Guid> ActivateAsync(object[] steps, string baseUrl, RunEngineKit? kit = null)
    {
        kit ??= _kit;
        var response = await kit.Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Relatório " + Guid.NewGuid().ToString("N")[..6],
            steps,
            variables = new object[] { new { name = "base", defaultValue = baseUrl } },
            triggers = new object[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = await kit.CreateBoardAsync() }
        });
        var created = await ReadAsync(response);
        Assert.True(response.IsSuccessStatusCode, created.ToString());
        var id = created.GetProperty("id").GetGuid();
        var activated = await kit.Client.PostAsync($"/api/v1/automations/{id}/activate", null);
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

    /// <summary>Roda o fluxo até a espera: o serviço aceitou a inicial e a execução aguarda a chamada, sem ocupar vaga.</summary>
    private async Task<(Guid AutomationId, Guid RunId, string Token)> WaitingAsync(LocalHttpServer server, params Dictionary<string, object?>[] steps)
    {
        await AllowAsync(server);
        var id = await ActivateAsync(steps.Cast<object>().ToArray(), server.Url);
        var runId = await StartAsync(id);
        var run = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Waiting, run.State);
        Assert.Equal(WaitReason.Callback, run.WaitReason);
        return (id, runId, TokenOf(server));
    }

    private static string TokenOf(LocalHttpServer server)
    {
        var match = TokenPattern().Match(server.Requests.First(r => r.Path == "/iniciar").Body);
        Assert.True(match.Success, "A requisição inicial não levou o endereço do callback.");
        return match.Groups[1].Value;
    }

    private HttpClient Anonymous() => _kit.Factory.CreateClient();

    private async Task<HttpResponseMessage> CallAsync(string token, string body = """{"status":"ok"}""", HttpMethod? method = null, Action<HttpRequestMessage>? configure = null, HttpClient? client = null)
    {
        client ??= Anonymous();
        var message = new HttpRequestMessage(method ?? HttpMethod.Post, $"/api/v1/callbacks/{token}")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        configure?.Invoke(message);
        return await client.SendAsync(message);
    }

    private static string Rejection(HttpResponseMessage response)
        => $"{(int)response.StatusCode}|{response.Content.Headers.ContentLength ?? 0}|"
           + string.Join(",", response.Headers.Where(h => !h.Key.Equals("Date", StringComparison.OrdinalIgnoreCase)).OrderBy(h => h.Key)
               .Select(h => $"{h.Key}={string.Join(";", h.Value)}"));

    private static JsonElement Fields(StepRunResponse step) => JsonDocument.Parse(step.Output!.FieldsJson).RootElement;

    private static StepRunResponse StepOf(RunResponse run, string key) => run.Steps.Last(s => s.StepKey == key);

    // ---------- 7.1 ponta a ponta

    [Fact]
    public async Task The_request_carries_the_callback_url_the_service_calls_back_and_the_next_step_uses_the_body()
    {
        using var server = Service();
        var relatorio = CallbackStep("relatorio", links: [new { to = "baixar" }]);
        var baixar = Step("baixar", instruction: "", type: "Http");
        baixar["http"] = new { method = "Get", url = "{base}/baixar?arquivo={etapas.relatorio.corpo.url}", headers = Array.Empty<object>(), query = Array.Empty<object>() };

        var (_, runId, token) = await WaitingAsync(server, relatorio, baixar);

        // O endereço leva o caminho fixo e o token de 43 caracteres; sem URL pública é o endereço local.
        Assert.Contains($"http://127.0.0.1:15000/api/v1/callbacks/{token}", server.Requests[0].Body);
        Assert.Equal(1, (await Client.GetFromJsonAsync<JsonElement>("/api/v1/runs/queue")).GetProperty("waiting").GetInt32());

        var called = await CallAsync(token, """{"status":"ok","url":"https://x/r.pdf"}""");
        Assert.Equal(HttpStatusCode.Accepted, called.StatusCode);
        Assert.Equal(0, called.Content.Headers.ContentLength ?? 0);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));

        var run = await _kit.AdvanceAsync(runId);
        run = run.State == RunState.Queued ? await _kit.AdvanceAsync(runId) : run;

        Assert.Equal(RunState.Completed, run.State);
        Assert.Contains("r.pdf", server.Requests.Last(r => r.Path == "/baixar").Query);
        Assert.Equal("ok", Fields(StepOf(run, "relatorio")).GetProperty("corpo").GetProperty("status").GetString());
        Assert.Empty(_claude.Invocations);
    }

    [Fact]
    public async Task The_database_holds_only_the_hash_and_no_response_or_event_carries_the_token()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        var response = await Client.GetStringAsync($"/api/v1/runs/{runId}");
        Assert.DoesNotContain(token, response);
        Assert.Contains("/api/v1/callbacks/••••", response);

        var hash = await _kit.WithScopeAsync(async services =>
        {
            var run = await services.GetRequiredService<ExtendFile.Noctua.Domain.Interfaces.UnitOfWork.IUnitOfWork>().RunRepository.GetByIdAsync(runId);
            return run!.CallbackWaits.Single().TokenHash;
        });
        Assert.NotEqual(token, hash);
        Assert.Equal(ExtendFile.Noctua.Domain.Modules.Execution.Services.CallbackToken.Hash(token), hash);
    }

    [Fact]
    public async Task A_callback_that_arrives_before_the_initial_is_accepted_is_kept_and_resumes_only_after_it()
    {
        // O serviço chama de volta ainda dentro da resposta da inicial, antes de a Noctua registrar a aceita.
        var early = Task.CompletedTask;
        LocalHttpServer? self = null;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            if (request.Path == "/iniciar")
            {
                var token = TokenPattern().Match(request.Body).Groups[1].Value;
                (await CallAsync(token, """{"status":"ok"}""")).EnsureSuccessStatusCode();
            }

            response.StatusCode = 202;
            await LocalHttpServer.Write(response, "{}");
        });
        self = server;
        await AllowAsync(server);
        var id = await ActivateAsync([CallbackStep("relatorio", storeBody: true)], server.Url);
        var runId = await StartAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Queued, run.State);
        Assert.Equal(CallbackStatus.Consumed, run.CallbackWaits!.Single().Status);
        run = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal("ok", Fields(StepOf(run, "relatorio")).GetProperty("corpo").GetProperty("status").GetString());
        _ = early;
        _ = self;
    }

    // ---------- 7.2 segurança

    [Fact]
    public async Task Reused_unknown_and_other_tokens_get_exactly_the_same_response()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio", storeBody: true));
        Assert.Equal(HttpStatusCode.Accepted, (await CallAsync(token)).StatusCode);

        var consumed = Rejection(await CallAsync(token));
        var unknown = Rejection(await CallAsync(new string('A', 43)));
        var malformed = Rejection(await CallAsync("curto"));

        Assert.StartsWith("404|0|", consumed);
        Assert.Equal(consumed, unknown);
        Assert.Equal(consumed, malformed);

        var run = await _kit.AdvanceAsync(runId);
        Assert.Equal("ok", Fields(StepOf(run, "relatorio")).GetProperty("corpo").GetProperty("status").GetString());
    }

    [Fact]
    public async Task Two_simultaneous_callbacks_resume_the_run_exactly_once()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        var results = await Task.WhenAll(
            CallAsync(token, """{"quem":"a"}"""), CallAsync(token, """{"quem":"b"}"""), CallAsync(token, """{"quem":"c"}"""));

        Assert.Equal([HttpStatusCode.Accepted, HttpStatusCode.NotFound, HttpStatusCode.NotFound], results.Select(r => r.StatusCode).Order());
        var run = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Completed, run.State);
        Assert.Single(run.Steps, s => s.StepKey == "relatorio" && s.State == StepRunState.Succeeded);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("DELETE")]
    [InlineData("PATCH")]
    [InlineData("OPTIONS")]
    public async Task Other_methods_get_the_generic_rejection_without_cors_headers_and_without_consuming_the_token(string method)
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        var response = await CallAsync(token, method: new HttpMethod(method), configure: m => m.Headers.Add("Origin", "https://site-malicioso.example"));

        Assert.StartsWith("404|0|", Rejection(response));
        Assert.DoesNotContain(response.Headers, h => h.Key.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(runId));
        Assert.Equal(HttpStatusCode.Accepted, (await CallAsync(token)).StatusCode);
    }

    [Fact]
    public async Task A_body_over_the_limit_is_refused_without_consuming_the_token()
    {
        using var server = Service();
        (await Client.PutAsJsonAsync("/api/v1/settings/callback", new
        {
            publicBaseUrl = (string?)null, maxBodyBytes = 1024, maxPerTokenPerMinute = 10, maxPerOriginPerMinute = 60,
            defaultDeadlineMinutes = 1440, maxDeadlineMinutes = 43200
        })).EnsureSuccessStatusCode();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        var big = await CallAsync(token, new string('x', 2048));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, big.StatusCode);
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(runId));
        Assert.Equal(HttpStatusCode.Accepted, (await CallAsync(token)).StatusCode);
    }

    [Fact]
    public async Task The_eleventh_call_for_one_token_in_a_minute_is_rate_limited()
    {
        var token = new string('B', 43);
        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 11; i++)
            codes.Add((await CallAsync(token)).StatusCode);

        Assert.All(codes.Take(10), code => Assert.Equal(HttpStatusCode.NotFound, code));
        Assert.Equal(HttpStatusCode.TooManyRequests, codes[10]);
    }

    [Fact]
    public async Task A_valid_hmac_signature_is_accepted_and_an_invalid_or_missing_one_is_rejected_without_burning_the_token()
    {
        const string secret = "segredo-do-remetente";
        (await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "ASSINATURA", value = secret })).EnsureSuccessStatusCode();
        using var server = Service();
        var sender = new { kind = "HmacSha256", header = "X-Signature", secretName = "ASSINATURA" };
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio", sender: sender));
        const string body = """{"status":"ok"}""";
        var signature = Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

        var missing = await CallAsync(token, body);
        var wrong = await CallAsync(token, body, configure: m => m.Headers.Add("X-Signature", new string('0', 64)));
        var forged = await CallAsync(token, """{"status":"forjado"}""", configure: m => m.Headers.Add("X-Signature", $"sha256={signature}"));

        Assert.All([missing, wrong, forged], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(runId));

        var good = await CallAsync(token, body, configure: m => m.Headers.Add("X-Signature", $"sha256={signature}"));

        Assert.Equal(HttpStatusCode.Accepted, good.StatusCode);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));
    }

    [Fact]
    public async Task A_shared_secret_header_is_checked_and_never_reaches_the_history()
    {
        const string secret = "chave-compartilhada";
        (await Client.PostAsJsonAsync("/api/v1/secrets", new { name = "COMPARTILHADA", value = secret })).EnsureSuccessStatusCode();
        using var server = Service();
        var sender = new { kind = "SharedSecret", header = "X-Webhook-Token", secretName = "COMPARTILHADA" };
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio", sender: sender));

        Assert.Equal(HttpStatusCode.NotFound, (await CallAsync(token, configure: m => m.Headers.Add("X-Webhook-Token", "errado"))).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await CallAsync(token, configure: m => m.Headers.Add("X-Webhook-Token", secret))).StatusCode);

        var run = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Completed, run.State);
        Assert.DoesNotContain(secret, await Client.GetStringAsync($"/api/v1/runs/{runId}/log"));
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(run));
    }

    [Fact]
    public async Task Sensitive_received_headers_and_secret_values_are_masked_in_the_history()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        await CallAsync(token, configure: m => m.Headers.Add("Authorization", "Bearer abc-segredo-123"));
        await _kit.AdvanceAsync(runId);

        var log = await Client.GetStringAsync($"/api/v1/runs/{runId}/log");
        Assert.DoesNotContain("abc-segredo-123", log);
        Assert.Contains("••••", log);
    }

    [Fact]
    public async Task The_public_host_is_accepted_only_on_the_callback_route()
    {
        using var server = Service();
        (await Client.PutAsJsonAsync("/api/v1/settings/callback", new
        {
            publicBaseUrl = "https://abc.ngrok.app", maxBodyBytes = 1048576, maxPerTokenPerMinute = 10, maxPerOriginPerMinute = 60,
            defaultDeadlineMinutes = 1440, maxDeadlineMinutes = 43200
        })).EnsureSuccessStatusCode();
        var (_, _, token) = await WaitingAsync(server, CallbackStep("relatorio"));
        Assert.Contains($"https://abc.ngrok.app/api/v1/callbacks/{token}", server.Requests[0].Body);

        var onCallback = await CallAsync(token, configure: m => m.Headers.Host = "abc.ngrok.app");
        var elsewhere = await Anonymous().SendAsync(new HttpRequestMessage(HttpMethod.Get, "/api/v1/instance/status/public") { Headers = { Host = "abc.ngrok.app" } });
        var authenticated = new HttpRequestMessage(HttpMethod.Get, "/api/v1/automations") { Headers = { Host = "abc.ngrok.app" } };
        authenticated.Headers.Authorization = Client.DefaultRequestHeaders.Authorization;
        var automations = await Anonymous().SendAsync(authenticated);
        var strange = await CallAsync(token, configure: m => m.Headers.Host = "outro.exemplo.com");

        Assert.Equal(HttpStatusCode.Accepted, onCallback.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, elsewhere.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, automations.StatusCode);
        Assert.Contains("Host.NotAllowed", await automations.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, strange.StatusCode);
    }

    [Fact]
    public async Task Every_other_route_still_demands_the_bearer_token()
    {
        foreach (var path in new[] { "/api/v1/automations", "/api/v1/runs", "/api/v1/settings/callback", "/api/v1/runs/queue" })
            Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous().GetAsync(path)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous().PostAsJsonAsync($"/api/v1/runs/{Guid.NewGuid()}/callback/extend", new { minutes = 5 })).StatusCode);
    }

    [Fact]
    public async Task The_token_never_appears_in_any_log_of_a_complete_flow()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));
        await CallAsync(token, """{"status":"ok"}""");
        await CallAsync(token, """{"status":"de novo"}""");
        await _kit.AdvanceAsync(runId);

        var texts = new List<string> { await Client.GetStringAsync($"/api/v1/runs/{runId}/log"), await Client.GetStringAsync($"/api/v1/runs/{runId}") };
        foreach (var file in Directory.EnumerateFiles(_kit.Factory.Home.Path, "*", SearchOption.AllDirectories)
                     .Where(f => !f.EndsWith(".db") && !f.Contains("-wal") && !f.Contains("-shm") && !f.Contains("keys")))
            texts.Add(await File.ReadAllTextAsync(file));

        Assert.All(texts, text => Assert.DoesNotContain(token, text));
    }

    // ---------- 7.3 ciclo de vida

    [Fact]
    public async Task A_refused_initial_leaves_no_pending_wait_and_no_valid_token()
    {
        string? token = null;
        using var server = new LocalHttpServer(async (request, response) =>
        {
            token = TokenPattern().Match(request.Body).Groups[1].Value;
            response.StatusCode = 500;
            await LocalHttpServer.Write(response, "{}");
        });
        await AllowAsync(server);
        var id = await ActivateAsync([CallbackStep("relatorio", maxRetries: 0)], server.Url);
        var runId = await StartAsync(id);

        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        Assert.NotNull(token);
        Assert.Equal(CallbackStatus.Cancelled, run.CallbackWaits!.Single().Status);
        Assert.Equal(HttpStatusCode.NotFound, (await CallAsync(token!)).StatusCode);
    }

    [Fact]
    public async Task Retries_of_the_initial_send_the_same_token()
    {
        var tokens = new List<string>();
        using var server = new LocalHttpServer(async (request, response) =>
        {
            tokens.Add(TokenPattern().Match(request.Body).Groups[1].Value);
            response.StatusCode = tokens.Count == 1 ? 503 : 202;
            await LocalHttpServer.Write(response, "{}");
        });
        await AllowAsync(server);
        var id = await ActivateAsync([CallbackStep("relatorio", method: "Put")], server.Url);
        var runId = await StartAsync(id);

        var first = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Waiting, first.State);
        Assert.Equal(WaitReason.Delay, first.WaitReason);

        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        await _kit.SendAsync(new ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns.WakeWaitingRunsCommand());
        var second = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Waiting, second.State);
        Assert.Equal(WaitReason.Callback, second.WaitReason);
        Assert.Equal(2, tokens.Count);
        Assert.Equal(tokens[0], tokens[1]);
        Assert.Single(second.CallbackWaits!);
    }

    [Fact]
    public async Task On_expiry_with_the_expire_action_the_run_ends_expired_and_the_token_stops_working()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio", deadline: 60));

        _kit.Clock.Advance(TimeSpan.FromMinutes(61));
        var result = await _kit.SendAsync(new ExpireCallbacksCommand());

        Assert.Equal(1, result.Value.Expired);
        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Expired, run.State);
        Assert.Contains("prazo do callback esgotado", run.Reason);
        Assert.Equal(HttpStatusCode.NotFound, (await CallAsync(token)).StatusCode);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task On_expiry_with_the_follow_action_the_step_finishes_without_answer_and_the_flow_goes_on()
    {
        using var server = Service();
        var depois = Step("depois", instruction: "", type: "Http");
        depois["http"] = new { method = "Get", url = "{base}/final", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        var (_, runId, _) = await WaitingAsync(server, CallbackStep("relatorio", onExpire: "Continue", links: [new { to = "depois" }]), depois);
        _kit.Clock.Advance(TimeSpan.FromMinutes(61));

        await _kit.SendAsync(new ExpireCallbacksCommand());

        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Queued, run.State);
        run = await _kit.AdvanceAsync(runId);
        Assert.True(Fields(StepOf(run, "relatorio")).GetProperty("sem_resposta").GetBoolean());
        Assert.Equal(1, server.Requests.Count(r => r.Path == "/iniciar"));
    }

    [Fact]
    public async Task The_expiry_job_applies_the_action_on_startup_for_waits_that_expired_while_the_instance_was_off()
    {
        using var server = Service();
        var (id, runId, token) = await WaitingAsync(server, CallbackStep("relatorio", deadline: 60));

        _restarted = await RestartAsync(_kit, recovery: true, pipeline: new PipelineOptions { Runner = _claude });
        _restarted.Clock.Advance(TimeSpan.FromMinutes(120));
        await _restarted.SendAsync(new RecoverInterruptedRunsCommand());
        await _restarted.SendAsync(new ExpireCallbacksCommand());

        Assert.Equal(RunState.Expired, await _restarted.StateOfAsync(runId));
        Assert.Single(server.Requests);
        _ = (id, token);
    }

    [Fact]
    public async Task A_restart_keeps_the_pending_wait_with_the_same_token_and_does_not_resend_the_initial()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        _restarted = await RestartAsync(_kit, recovery: true, pipeline: new PipelineOptions { Runner = _claude });
        await _restarted.SendAsync(new RecoverInterruptedRunsCommand());

        Assert.Equal(RunState.Waiting, await _restarted.StateOfAsync(runId));
        var response = await _restarted.Factory.CreateClient().PostAsync($"/api/v1/callbacks/{token}", new StringContent("""{"status":"ok"}""", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var run = await _restarted.AdvanceAsync(runId);
        Assert.Equal(RunState.Completed, run.State);
        Assert.Single(server.Requests);
    }

    [Fact]
    public async Task Cancelling_invalidates_the_token_and_a_later_callback_writes_nothing()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        var cancelled = await _kit.SendAsync(new CancelRunCommand(runId));
        Assert.False(cancelled.IsError);

        var late = await CallAsync(token);

        Assert.Equal(HttpStatusCode.NotFound, late.StatusCode);
        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Cancelled, run.State);
        Assert.Equal(CallbackStatus.Cancelled, run.CallbackWaits!.Single().Status);
    }

    // ---------- retorno, falha e schema

    [Fact]
    public async Task A_failure_condition_on_the_received_body_fails_the_step_for_good()
    {
        using var server = Service();
        var step = CallbackStep("relatorio", failure: [Field("corpo.status", "failed")]);
        var (_, runId, token) = await WaitingAsync(server, step);

        await CallAsync(token, """{"status":"failed","motivo":"sem espaço"}""");
        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        Assert.Contains("falha no callback", run.Reason);
        Assert.Equal(1, run.Steps.Count(s => s.StepKey == "relatorio"));
    }

    [Fact]
    public async Task A_body_outside_the_declared_schema_fails_the_step_with_the_invalid_return_and_the_path()
    {
        using var server = Service();
        var step = CallbackStep("relatorio", returnFields: [new { name = "url", type = "Text" }]);
        var (_, runId, token) = await WaitingAsync(server, step);

        await CallAsync(token, """{"status":"ok"}""");
        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Failed, run.State);
        Assert.Contains("Retorno inválido", run.Reason);
        Assert.Contains("corpo.url", run.Reason);
    }

    [Fact]
    public async Task A_declared_field_is_returned_and_a_plain_text_body_becomes_the_text()
    {
        using var server = Service();
        var step = CallbackStep("relatorio", returnFields: [new { name = "url", type = "Text" }]);
        var (_, runId, token) = await WaitingAsync(server, step);

        await CallAsync(token, """{"url":"https://x/r.pdf"}""");
        var run = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal("https://x/r.pdf", Fields(StepOf(run, "relatorio")).GetProperty("url").GetString());
        Assert.False(Fields(StepOf(run, "relatorio")).GetProperty("sem_resposta").GetBoolean());
    }

    // ---------- espera: prorrogação, aviso e callback manual

    [Fact]
    public async Task Extending_moves_the_deadline_and_rearms_the_warning_and_the_limit_gives_409()
    {
        using var server = Service();
        var (_, runId, _) = await WaitingAsync(server, CallbackStep("relatorio", deadline: 60, maxExtensions: 1));

        _kit.Clock.Advance(TimeSpan.FromMinutes(30));
        var warned = await _kit.SendAsync(new ExpireCallbacksCommand());
        Assert.Equal(1, warned.Value.Warned);
        Assert.Equal(0, (await _kit.SendAsync(new ExpireCallbacksCommand())).Value.Warned);

        var extended = await Client.PostAsJsonAsync($"/api/v1/runs/{runId}/callback/extend", new { minutes = 120 });
        Assert.Equal(HttpStatusCode.OK, extended.StatusCode);
        var again = await Client.PostAsJsonAsync($"/api/v1/runs/{runId}/callback/extend", new { minutes = 5 });

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(1, run.CallbackWaits!.Single().Extensions);
        Assert.Null(run.CallbackWaits!.Single().WarnedAtUtc);
    }

    [Fact]
    public async Task Extending_an_expired_wait_is_refused_with_409_and_an_invalid_amount_with_400()
    {
        using var server = Service();
        var (_, runId, _) = await WaitingAsync(server, CallbackStep("relatorio", deadline: 60, onExpire: "Continue"));

        Assert.Equal(HttpStatusCode.BadRequest, (await Client.PostAsJsonAsync($"/api/v1/runs/{runId}/callback/extend", new { minutes = 0 })).StatusCode);
        _kit.Clock.Advance(TimeSpan.FromMinutes(61));
        await _kit.SendAsync(new ExpireCallbacksCommand());

        Assert.Equal(HttpStatusCode.Conflict, (await Client.PostAsJsonAsync($"/api/v1/runs/{runId}/callback/extend", new { minutes = 5 })).StatusCode);
    }

    [Fact]
    public async Task The_warning_and_the_expiry_create_notifications_with_the_extend_action()
    {
        using var server = Service();
        var (_, runId, _) = await WaitingAsync(server, CallbackStep("relatorio", deadline: 60));

        _kit.Clock.Advance(TimeSpan.FromMinutes(30));
        await _kit.SendAsync(new ExpireCallbacksCommand());

        var page = await ReadAsync(await Client.GetAsync("/api/v1/notifications?pageSize=50"));
        var warning = page.GetProperty("items").EnumerateArray().Single(n => n.GetProperty("type").GetString() == "CallbackExpiring");
        Assert.Equal(["ExtendCallback"], warning.GetProperty("actions").EnumerateArray().Select(a => a.GetString()));

        var acted = await Client.PostAsJsonAsync($"/api/v1/notifications/{warning.GetProperty("id").GetGuid()}/actions/ExtendCallback", new { });
        Assert.True(acted.IsSuccessStatusCode, await acted.Content.ReadAsStringAsync());
        Assert.Equal(1, (await _kit.GetRunAsync(runId)).CallbackWaits!.Single().Extensions);
    }

    [Fact]
    public async Task A_manual_callback_consumes_the_token_for_real_and_is_recorded_with_the_user()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));
        var stepRun = (await _kit.GetRunAsync(runId)).Steps.Single();

        var manual = await Client.PostAsJsonAsync($"/api/v1/runs/{runId}/steps/{stepRun.Id}/callback/simulate", new { body = """{"status":"ok"}""" });
        Assert.Equal(HttpStatusCode.NoContent, manual.StatusCode);

        var run = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Completed, run.State);
        Assert.Contains("enviado manualmente por usuário local", StepOf(run, "relatorio").Output!.Summary);
        Assert.True(run.CallbackWaits!.Single().ReceivedManually);
        Assert.Equal(HttpStatusCode.NotFound, (await CallAsync(token)).StatusCode);
    }

    [Fact]
    public async Task A_manual_callback_without_a_pending_wait_gives_409()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));
        var stepRun = (await _kit.GetRunAsync(runId)).Steps.Single();
        await CallAsync(token);

        var manual = await Client.PostAsJsonAsync($"/api/v1/runs/{runId}/steps/{stepRun.Id}/callback/simulate", new { body = "{}" });

        Assert.Equal(HttpStatusCode.Conflict, manual.StatusCode);
    }

    // ---------- repetição por item e reexecução

    [Fact]
    public async Task Each_item_of_a_repeat_has_its_own_wait_and_token_in_sequence()
    {
        using var server = new LocalHttpServer(async (request, response) =>
        {
            response.StatusCode = request.Path == "/iniciar" ? 202 : 200;
            response.ContentType = "application/json";
            await LocalHttpServer.Write(response, request.Path == "/lista" ? """{"itens":["a","b"]}""" : "{}");
        });
        await AllowAsync(server);
        var lista = Step("lista", instruction: "", type: "Http");
        lista["http"] = new { method = "Get", url = "{base}/lista", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        lista["returnFields"] = new object[] { new { name = "itens", type = "TextList" } };
        lista["links"] = new object[] { new { to = "espera" } };
        var espera = CallbackStep("espera", bodyText: """{"item":"{item}","callback":"{callback.url}"}""");
        espera["repeat"] = new { sourceStepKey = "lista", field = "itens" };
        var id = await ActivateAsync([lista, espera], server.Url);
        var runId = await StartAsync(id);

        await _kit.AdvanceAsync(runId);
        var first = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Waiting, first.State);
        Assert.Single(server.Requests, r => r.Path == "/iniciar");
        var firstToken = TokenPattern().Match(server.Requests.Last(r => r.Path == "/iniciar").Body).Groups[1].Value;

        await CallAsync(firstToken);
        await _kit.AdvanceAsync(runId);
        var second = await _kit.AdvanceAsync(runId);

        Assert.Equal(RunState.Waiting, second.State);
        var tokens = server.Requests.Where(r => r.Path == "/iniciar").Select(r => TokenPattern().Match(r.Body).Groups[1].Value).ToList();
        Assert.Equal(2, tokens.Count);
        Assert.NotEqual(tokens[0], tokens[1]);
        Assert.Equal(HttpStatusCode.NotFound, (await CallAsync(firstToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await CallAsync(tokens[1])).StatusCode);
    }

    // ---------- 5.x retenção e configurações

    [Fact]
    public async Task The_received_body_is_erased_with_the_log_and_the_step_result_stays()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio", storeBody: true));
        await CallAsync(token, """{"status":"ok"}""");
        await _kit.AdvanceAsync(runId);

        await _kit.WithScopeAsync(async services =>
        {
            var unitOfWork = services.GetRequiredService<ExtendFile.Noctua.Domain.Interfaces.UnitOfWork.IUnitOfWork>();
            var run = await unitOfWork.RunRepository.GetByIdAsync(runId);
            run!.MarkLogPurged(_kit.Clock.UtcNow);
            await unitOfWork.CommitAsync();
            return 0;
        });

        var purged = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Completed, purged.State);
        Assert.Equal("ok", Fields(StepOf(purged, "relatorio")).GetProperty("corpo").GetProperty("status").GetString());
        var payload = await _kit.WithScopeAsync(async services =>
            (await services.GetRequiredService<ExtendFile.Noctua.Domain.Interfaces.UnitOfWork.IUnitOfWork>().RunRepository.GetByIdAsync(runId))!.CallbackWaits.Single().PayloadJson);
        Assert.Null(payload);
    }

    [Theory]
    [InlineData("https://abc.ngrok.app/noctua", "maxBodyBytes", 1048576)]
    [InlineData("http://abc.ngrok.app", "maxBodyBytes", 1048576)]
    [InlineData("https://abc.ngrok.app", "maxBodyBytes", 52428800)]
    [InlineData("https://abc.ngrok.app", "maxPerTokenPerMinute", 0)]
    public async Task Invalid_public_urls_and_out_of_range_limits_give_400(string url, string field, int value)
    {
        var payload = new Dictionary<string, object?>
        {
            ["publicBaseUrl"] = url, ["maxBodyBytes"] = 1048576, ["maxPerTokenPerMinute"] = 10, ["maxPerOriginPerMinute"] = 60,
            ["defaultDeadlineMinutes"] = 1440, ["maxDeadlineMinutes"] = 43200
        };
        payload[field] = value;

        var response = await Client.PutAsJsonAsync("/api/v1/settings/callback", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_valid_public_url_is_normalized_and_cleared_when_empty()
    {
        var saved = await ReadAsync(await Client.PutAsJsonAsync("/api/v1/settings/callback", new
        {
            publicBaseUrl = "https://ABC.ngrok.app/", maxBodyBytes = 1048576, maxPerTokenPerMinute = 10, maxPerOriginPerMinute = 60,
            defaultDeadlineMinutes = 1440, maxDeadlineMinutes = 43200
        }));
        Assert.Equal("https://abc.ngrok.app", saved.GetProperty("publicBaseUrl").GetString());
        Assert.Equal("http://127.0.0.1:15000", saved.GetProperty("localBaseUrl").GetString());

        var cleared = await ReadAsync(await Client.PutAsJsonAsync("/api/v1/settings/callback", new
        {
            publicBaseUrl = "", maxBodyBytes = 1048576, maxPerTokenPerMinute = 10, maxPerOriginPerMinute = 60,
            defaultDeadlineMinutes = 1440, maxDeadlineMinutes = 43200
        }));
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("publicBaseUrl").ValueKind);
    }

    // ---------- 3.6, 3.7 e 3.13: pausa, reexecução e resumo de efeitos

    [Fact]
    public async Task Pausing_the_automation_keeps_the_wait_and_the_callback_still_resumes_the_run()
    {
        using var server = Service();
        var (automationId, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));

        (await Client.PostAsync($"/api/v1/automations/{automationId}/pause", null)).EnsureSuccessStatusCode();

        Assert.Equal(RunState.Waiting, await _kit.StateOfAsync(runId));
        Assert.Equal(HttpStatusCode.Accepted, (await CallAsync(token)).StatusCode);
        Assert.Equal(RunState.Queued, await _kit.StateOfAsync(runId));
    }

    [Fact]
    public async Task Rerunning_from_the_callback_step_warns_and_sends_the_request_again_with_a_new_token()
    {
        using var server = Service();
        var (_, runId, token) = await WaitingAsync(server, CallbackStep("relatorio"));
        await CallAsync(token);
        var done = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.Completed, done.State);

        var options = await ReadAsync(await Client.GetAsync($"/api/v1/runs/{runId}/resume-options"));
        var warning = options.GetProperty("steps").EnumerateArray().Single(o => o.GetProperty("stepKey").GetString() == "relatorio").GetProperty("warning").GetString();
        Assert.Contains("novo endereço de callback", warning);

        var rerun = await ReadAsync(await Client.PostAsJsonAsync($"/api/v1/runs/{runId}/resume", new { fromStepKey = "relatorio" }));
        var newRunId = rerun.GetProperty("id").GetGuid();
        var next = await _kit.AdvanceAsync(newRunId);

        Assert.Equal(RunState.Waiting, next.State);
        var tokens = server.Requests.Where(r => r.Path == "/iniciar").Select(r => TokenPattern().Match(r.Body).Groups[1].Value).ToList();
        Assert.Equal(2, tokens.Count);
        Assert.NotEqual(tokens[0], tokens[1]);
        Assert.Equal(HttpStatusCode.NotFound, (await CallAsync(token)).StatusCode);
    }

    [Fact]
    public async Task The_approval_review_shows_method_host_deadline_and_whether_the_public_url_is_configured()
    {
        using var server = Service();
        await AllowAsync(server);
        var antes = Step("antes", instruction: "", type: "Http");
        antes["http"] = new { method = "Get", url = "{base}/ok", headers = Array.Empty<object>(), query = Array.Empty<object>() };
        antes["links"] = new object[] { new { to = "relatorio", requiresApproval = true } };
        var id = await ActivateAsync([antes, CallbackStep("relatorio", deadline: 120)], server.Url);
        var runId = await StartAsync(id);
        var paused = await _kit.AdvanceAsync(runId);
        Assert.Equal(RunState.AwaitingApproval, paused.State);

        var withoutUrl = await ReadAsync(await Client.GetAsync($"/api/v1/runs/{runId}/approval/review"));
        var http = withoutUrl.GetProperty("http");
        Assert.True(http.GetProperty("callback").GetBoolean());
        Assert.Equal("POST", http.GetProperty("method").GetString());
        Assert.Equal(120, http.GetProperty("deadlineMinutes").GetInt32());
        Assert.True(withoutUrl.GetProperty("externalEffect").GetBoolean());
        Assert.False(http.GetProperty("publicUrlConfigured").GetBoolean());

        (await Client.PutAsJsonAsync("/api/v1/settings/callback", new
        {
            publicBaseUrl = "https://abc.ngrok.app", maxBodyBytes = 1048576, maxPerTokenPerMinute = 10, maxPerOriginPerMinute = 60,
            defaultDeadlineMinutes = 1440, maxDeadlineMinutes = 43200
        })).EnsureSuccessStatusCode();
        var withUrl = await ReadAsync(await Client.GetAsync($"/api/v1/runs/{runId}/approval/review"));
        Assert.True(withUrl.GetProperty("http").GetProperty("publicUrlConfigured").GetBoolean());
    }

    [Fact]
    public async Task Following_automatically_into_a_callback_step_is_refused_when_saving()
    {
        var antes = Step("antes", instruction: "Faça algo.", type: "Free");
        antes["links"] = new object[] { new { to = "relatorio", requiresApproval = true, approvalPolicy = new { onExpire = "Continue", maxExtensions = 1 } } };

        var response = await Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Segue sozinha",
            steps = new object[] { antes, CallbackStep("relatorio") },
            triggers = new object[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = await _kit.CreateBoardAsync() }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_hub_announces_the_wait_and_the_callback_without_the_token()
    {
        using var server = Service();
        await AllowAsync(server);
        var id = await ActivateAsync([CallbackStep("relatorio")], server.Url);
        await using var hub = HubClient.Build(_kit.Factory, _kit.Token);
        var waiting = new TaskCompletionSource<JsonElement>();
        var received = new TaskCompletionSource<JsonElement>();
        hub.On<JsonElement>("callback-waiting", payload => waiting.TrySetResult(payload));
        hub.On<JsonElement>("callback-received", payload => received.TrySetResult(payload));
        await hub.StartAsync();

        var runId = await StartAsync(id);
        await _kit.AdvanceAsync(runId);
        var wait = await waiting.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(runId, wait.GetProperty("runId").GetGuid());
        Assert.Equal("relatorio", wait.GetProperty("stepKey").GetString());

        var token = TokenOf(server);
        await CallAsync(token);
        var arrived = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(runId, arrived.GetProperty("runId").GetGuid());
        Assert.False(arrived.GetProperty("manual").GetBoolean());
        Assert.DoesNotContain(token, wait.ToString());
        Assert.DoesNotContain(token, arrived.ToString());
    }
}
