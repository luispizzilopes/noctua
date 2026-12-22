using System.Text.Json;
using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Application.Modules.Execution.Http;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline.Steps;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Application.Execution;

/// <summary>Montagem, envio, classificação, mascaramento e retorno da etapa HTTP, com um cliente de teste (RN-H03 a RN-H12).</summary>
public class HttpStepUnitTests
{
    private const string Token = "s3gredo-xyz";

    // ---------- dublês

    private sealed class Secrets : ISecretResolver
    {
        public Dictionary<string, string> Values { get; } = new() { ["API_TOKEN"] = Token };

        public Task<ErrorOr<IReadOnlyDictionary<string, string>>> ResolveAsync(IEnumerable<string> names, CancellationToken cancellationToken = default)
        {
            var result = new Dictionary<string, string>();
            foreach (var name in names)
            {
                if (!Values.TryGetValue(name, out var value))
                    return Task.FromResult<ErrorOr<IReadOnlyDictionary<string, string>>>(Error.Validation("Secret", $"O segredo \"{name}\" não existe no cofre."));
                result[name] = value;
            }

            return Task.FromResult<ErrorOr<IReadOnlyDictionary<string, string>>>(result);
        }
    }

    private sealed class Masker : ISecretMasker
    {
        public string Mask(string? text) => text?.Replace(Token, ISecretMasker.Replacement) ?? string.Empty;
    }

    private sealed class Client : IHttpStepClient
    {
        private readonly Queue<HttpSendResult> _results;
        public List<HttpRequestMessageSpec> Sent { get; } = [];

        public Client(params HttpSendResult[] results) => _results = new Queue<HttpSendResult>(results);

        public Task<HttpSendResult> SendAsync(HttpRequestMessageSpec request, CancellationToken cancellationToken)
        {
            Sent.Add(request);
            return Task.FromResult(_results.Count > 1 ? _results.Dequeue() : _results.Peek());
        }
    }

    private sealed class MemoryLog : IRunLogStore
    {
        public List<RunLogEntry> Entries { get; } = [];
        public Task AppendAsync(Guid runId, IReadOnlyList<RunLogEntry> entries, CancellationToken cancellationToken = default) { Entries.AddRange(entries); return Task.CompletedTask; }
        public Task DeleteAsync(Guid runId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<RunLogPage> ReadAsync(Guid runId, int skip, int take, CancellationToken cancellationToken = default) => Task.FromResult(new RunLogPage(Entries, Entries.Count));
    }

    private sealed class NullRealtime : IRealtimeNotifier
    {
        public bool HasConnectedClients => false;
        public Task PublishAsync(string eventName, object payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DisconnectAllAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static HttpSendResult Ok(int status, string body, string contentType = "application/json", params (string, string)[] headers)
        => HttpSendResult.Ok(new HttpResponseSnapshot(status, headers.Select(h => new HttpPair(h.Item1, h.Item2)).ToList(), body, contentType, 12));

    private static StepHttp Http(
        HttpVerb method = HttpVerb.Get, string url = "https://api.exemplo.com/jobs", IReadOnlyList<HttpPair>? headers = null,
        IReadOnlyList<HttpPair>? query = null, HttpBody? body = null, IReadOnlyList<int>? accepted = null, bool retry = false, bool store = false)
        => new(method, url, headers ?? [], query ?? [], body, accepted, RetryNonIdempotent: retry, StoreBody: store);

    private static (StepExecutionContext Context, MemoryLog Log, FakeClock Clock) Context(
        StepHttp http, IReadOnlyList<ReturnField>? fields = null, int attempt = 1, Dictionary<string, StepOutput>? previous = null,
        IReadOnlyList<StepDocument>? others = null, Guid? runId = null)
    {
        var step = new StepDocument("criar", "Criar", "", ActionType.Http, Http: http, ReturnFields: fields ?? []);
        var definition = new AutomationDocument("Auto", Steps: [step, .. others ?? []]);
        var request = new StepExecutionRequest(
            runId ?? Guid.NewGuid(), Guid.NewGuid(), "Auto", definition, step, null, attempt,
            new Dictionary<string, string>(), previous ?? new Dictionary<string, StepOutput>(), false, StepRunId: Guid.NewGuid());
        var clock = new FakeClock();
        var log = new MemoryLog();
        var masker = new Masker();
        var session = new RunLogSession(request.RunId, request.StepRunId, attempt, masker, log, new NullRealtime(), clock);
        return (new StepExecutionContext(request, masker, session, clock.UtcNow), log, clock);
    }

    private static SendHttpStep Step(Client client, FakeClock? clock = null, Secrets? secrets = null)
        => new(new HttpRequestBuilder(secrets ?? new Secrets()), client, clock ?? new FakeClock());

    private static async Task<StepOutcome> Run(StepHttp http, Client client, IReadOnlyList<ReturnField>? fields = null, Action<Secrets>? secrets = null)
    {
        var (context, _, clock) = Context(http, fields);
        var store = new Secrets();
        secrets?.Invoke(store);
        return (await Step(client, clock, store).ExecuteAsync(context, CancellationToken.None))!;
    }

    // ---------- 3.1 montagem

    private static RenderContext Render(Dictionary<string, StepOutput>? previous = null, Dictionary<string, string>? values = null, string[]? defined = null)
        => new(defined ?? [], values ?? [], null, previous ?? [], new DateTime(2026, 12, 22), new Dictionary<string, string>());

    private static Task<ErrorOr<HttpRequestMessageSpec>> Build(StepHttp http, RenderContext? context = null, Secrets? secrets = null, string? key = null)
        => new HttpRequestBuilder(secrets ?? new Secrets()).BuildAsync(http, context ?? Render(), new Masker(), TimeSpan.FromSeconds(30), key, CancellationToken.None);

    [Fact]
    public async Task Markers_secrets_query_and_headers_are_resolved_and_the_display_version_is_masked()
    {
        var http = Http(HttpVerb.Post, "https://api.exemplo.com/jobs/{etapas.anterior.id}",
            [new HttpPair("Authorization", "Bearer {segredos.API_TOKEN}"), new HttpPair("X-Api-Key", "abc123"), new HttpPair("Content-Type", "application/json")],
            [new HttpPair("token", "{segredos.API_TOKEN}"), new HttpPair("q", "a b")],
            new HttpBody(HttpBodyKind.Json, """{"segredo":"{segredos.API_TOKEN}","tema":"{tema}"}"""));
        var previous = new Dictionary<string, StepOutput> { ["anterior"] = new("ok", """{"id":"42"}""") };

        var spec = (await Build(http, Render(previous, new() { ["tema"] = "metas" }, ["tema"]))).Value;

        Assert.Equal($"https://api.exemplo.com/jobs/42?token={Token}&q=a%20b", spec.Url);
        Assert.Equal("Bearer " + Token, spec.Headers.Single(h => h.Name == "Authorization").Value);
        Assert.Equal($$"""{"segredo":"{{Token}}","tema":"metas"}""", spec.Body);
        Assert.Equal("application/json", spec.ContentType);
        Assert.DoesNotContain(spec.Headers, h => h.Name == "Content-Type");

        Assert.DoesNotContain(Token, spec.DisplayUrl);
        Assert.Contains("token=••••", spec.DisplayUrl);
        Assert.Equal("Bearer ••••", spec.DisplayHeaders.Single(h => h.Name == "Authorization").Value);
        Assert.Equal("••••", spec.DisplayHeaders.Single(h => h.Name == "X-Api-Key").Value);
        Assert.DoesNotContain(Token, spec.DisplayBody);
    }

    [Fact]
    public async Task A_missing_marker_or_secret_is_a_configuration_error_naming_it()
    {
        var marker = await Build(Http(url: "https://x.com/{etapas.nao_existe.campo}"));
        var secret = await Build(Http(headers: [new HttpPair("Authorization", "{segredos.NAO_EXISTE}")]));

        Assert.True(marker.IsError);
        Assert.Contains("nao_existe", marker.FirstError.Description);
        Assert.True(secret.IsError);
        Assert.Contains("NAO_EXISTE", secret.FirstError.Description);
    }

    [Fact]
    public async Task A_form_body_is_encoded_and_a_non_http_url_after_rendering_is_refused()
    {
        var form = (await Build(Http(HttpVerb.Post, body: new HttpBody(HttpBodyKind.Form, Form: [new HttpPair("a b", "c&d"), new HttpPair("t", "{segredos.API_TOKEN}")])))).Value;
        Assert.Equal($"a%20b=c%26d&t={Token}", form.Body);
        Assert.Equal("application/x-www-form-urlencoded", form.ContentType);
        Assert.Equal("a%20b=c%26d&t=••••", form.DisplayBody);

        var bad = await Build(Http(url: "{base}/x"), Render(values: new() { ["base"] = "file:///etc" }, defined: ["base"]));
        Assert.True(bad.IsError);
    }

    [Fact]
    public async Task The_idempotency_key_is_added_unless_the_user_already_defined_one()
    {
        var added = (await Build(Http(HttpVerb.Post), key: "k1")).Value;
        var kept = (await Build(Http(HttpVerb.Post, headers: [new HttpPair("idempotency-key", "meu")]), key: "k1")).Value;

        Assert.Equal("k1", added.Headers.Single(h => h.Name == "Idempotency-Key").Value);
        Assert.Equal("meu", kept.Headers.Single(h => h.Name.Equals("Idempotency-Key", StringComparison.OrdinalIgnoreCase)).Value);
    }

    [Fact]
    public void Nested_paths_into_the_body_resolve_in_the_renderer()
    {
        var previous = new Dictionary<string, StepOutput> { ["criar"] = new("ok", """{"status":201,"corpo":{"id":"42","itens":[{"nome":"a"},{"nome":"b"}]}}""") };

        var result = InstructionRenderer.Render("{etapas.criar.corpo.id}/{etapas.criar.corpo.itens.1.nome}/{etapas.criar.status}", Render(previous));

        Assert.Equal("42/b/201", result.Value);
        Assert.True(InstructionRenderer.Render("{etapas.criar.corpo.nada}", Render(previous)).IsError);
    }

    // ---------- 3.2 / 3.3 passo

    [Fact]
    public async Task Other_action_types_are_left_to_the_next_step()
    {
        var step = new StepDocument("a", "A", "x", ActionType.Free);
        var request = new StepExecutionRequest(Guid.NewGuid(), Guid.NewGuid(), "Auto", new AutomationDocument("Auto", Steps: [step]), step, null, 1,
            new Dictionary<string, string>(), new Dictionary<string, StepOutput>(), false);
        var context = new StepExecutionContext(request, new Masker(), new RunLogSession(Guid.NewGuid(), Guid.NewGuid(), 1, new Masker(), new MemoryLog(), new NullRealtime(), new FakeClock()), FakeClock.DefaultNow);

        Assert.Null(await Step(new Client(Ok(200, "{}"))).ExecuteAsync(context, CancellationToken.None));
    }

    [Fact]
    public async Task A_json_response_becomes_the_step_return_with_the_standard_fields()
    {
        var outcome = await Run(Http(), new Client(Ok(200, """{"id":"42","estado":"ok"}""", headers: [("Set-Cookie", "sessao=xyz"), ("X-Req", "1")])),
            fields: [new ReturnField("id", ReturnFieldType.Text)]);

        Assert.Equal(StepOutcomeKind.Succeeded, outcome.Kind);
        using var fields = JsonDocument.Parse(outcome.Output!.FieldsJson);
        var root = fields.RootElement;
        Assert.Equal(200, root.GetProperty("status").GetInt32());
        Assert.Equal(12, root.GetProperty("duracao_ms").GetInt32());
        Assert.Equal("42", root.GetProperty("id").GetString());
        Assert.Equal("••••", root.GetProperty("cabecalhos").GetProperty("Set-Cookie").GetString());
        Assert.Equal("1", root.GetProperty("cabecalhos").GetProperty("X-Req").GetString());
        Assert.False(root.TryGetProperty("corpo", out _));   // nada o usa depois e a etapa não guarda o corpo
        Assert.Contains("200", outcome.Output.Summary);
    }

    [Fact]
    public async Task The_body_is_kept_only_when_stored_or_used_by_a_later_step()
    {
        var response = Ok(200, """{"id":"42"}""");

        var stored = await Run(Http(store: true), new Client(response));
        Assert.Equal("42", JsonDocument.Parse(stored.Output!.FieldsJson).RootElement.GetProperty("corpo").GetProperty("id").GetString());

        var later = new StepDocument("usar", "Usar", "id: {etapas.criar.corpo.id}", ActionType.Free);
        var (context, _, clock) = Context(Http(), others: [later]);
        var used = await Step(new Client(response), clock).ExecuteAsync(context, CancellationToken.None);
        Assert.True(JsonDocument.Parse(used!.Output!.FieldsJson).RootElement.TryGetProperty("corpo", out _));
    }

    [Fact]
    public async Task A_status_outside_the_criterion_fails_as_permanent_and_a_listed_one_succeeds()
    {
        var refused = await Run(Http(), new Client(Ok(403, "{}")));
        Assert.Equal(FailureKind.Permanent, refused.Failure!.Kind);
        Assert.False(refused.Failure.CanRetry);

        var accepted = await Run(Http(accepted: [404]), new Client(Ok(404, "{}")));
        Assert.Equal(StepOutcomeKind.Succeeded, accepted.Kind);
        Assert.Equal(404, JsonDocument.Parse(accepted.Output!.FieldsJson).RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Declared_fields_are_validated_with_the_path_of_the_error()
    {
        var missing = await Run(Http(), new Client(Ok(200, """{"outro":1}""")), [new ReturnField("id", ReturnFieldType.Text)]);
        Assert.Equal(FailureKind.InvalidOutput, missing.Failure!.Kind);
        Assert.Contains("corpo.id", missing.Failure.Message);

        var wrongType = await Run(Http(), new Client(Ok(200, """{"id":7}""")), [new ReturnField("id", ReturnFieldType.Text)]);
        Assert.Equal(FailureKind.InvalidOutput, wrongType.Failure!.Kind);
        Assert.Contains("corpo.id", wrongType.Failure.Message);

        var text = await Run(Http(), new Client(Ok(200, "olá", "text/plain")), [new ReturnField("id", ReturnFieldType.Text)]);
        Assert.Equal(FailureKind.InvalidOutput, text.Failure!.Kind);

        var noFields = await Run(Http(), new Client(Ok(200, "olá", "text/plain")));
        Assert.Equal(StepOutcomeKind.Succeeded, noFields.Kind);
        Assert.Equal("olá", JsonDocument.Parse(noFields.Output!.FieldsJson).RootElement.GetProperty("conteudo").GetString());
    }

    [Fact]
    public async Task Transport_errors_are_classified_into_retry_or_configuration_failures()
    {
        var timeout = await Run(Http(), new Client(HttpSendResult.Fail(HttpTransportError.Timeout, "tempo")));
        Assert.Equal(FailureKind.Temporary, timeout.Failure!.Kind);

        var blocked = await Run(Http(), new Client(HttpSendResult.Fail(HttpTransportError.DestinationBlocked, "bloqueado")));
        Assert.Equal(FailureKind.Configuration, blocked.Failure!.Kind);

        var big = await Run(Http(), new Client(HttpSendResult.Fail(HttpTransportError.ResponseTooLarge, "grande")));
        Assert.Equal(FailureKind.Permanent, big.Failure!.Kind);
    }

    [Fact]
    public async Task A_json_array_of_objects_with_nested_lists_is_returned_and_masked_without_crashing()
    {
        // Regressão: o ViaCEP devolve uma lista de objetos; mascarar reatribuía nós que já tinham pai.
        var body = "[{\"cep\":\"13690-000\",\"tags\":[\"a\",\"" + Token + "\"],\"sub\":{\"x\":[{\"y\":\"" + Token + "\"}]}},{\"cep\":\"13690-001\"}]";

        var outcome = await Run(Http(store: true), new Client(Ok(200, body)));

        Assert.Equal(StepOutcomeKind.Succeeded, outcome.Kind);
        var corpo = JsonDocument.Parse(outcome.Output!.FieldsJson).RootElement.GetProperty("corpo");
        Assert.Equal(2, corpo.GetArrayLength());
        Assert.Equal("13690-000", corpo[0].GetProperty("cep").GetString());
        Assert.Equal("••••", corpo[0].GetProperty("tags")[1].GetString());
        Assert.Equal("••••", corpo[0].GetProperty("sub").GetProperty("x")[0].GetProperty("y").GetString());
        Assert.DoesNotContain(Token, outcome.Output.FieldsJson);
    }

    // ---------- 3.4 nova tentativa

    [Fact]
    public async Task A_503_on_get_is_retryable_and_then_succeeds()
    {
        var client = new Client(Ok(503, "{}"), Ok(200, "{}"));

        var first = await Run(Http(), client);
        var second = await Run(Http(), client);

        Assert.Equal(FailureKind.Temporary, first.Failure!.Kind);
        Assert.True(first.Failure.CanRetry);
        Assert.Null(first.Failure.RetryLimit);
        Assert.Equal(StepOutcomeKind.Succeeded, second.Kind);
    }

    [Fact]
    public async Task Post_and_patch_are_not_repeated_by_default()
    {
        foreach (var method in new[] { HttpVerb.Post, HttpVerb.Patch })
        {
            var outcome = await Run(Http(method), new Client(Ok(503, "{}")));

            Assert.Equal(0, outcome.Failure!.RetryLimit);
            Assert.Contains("não é repetida", outcome.Failure.Message);
        }

        Assert.Null((await Run(Http(HttpVerb.Put), new Client(Ok(503, "{}")))).Failure!.RetryLimit);
    }

    [Fact]
    public async Task A_post_with_repetition_sends_the_same_idempotency_key_on_every_attempt_and_a_new_one_per_run()
    {
        var client = new Client(Ok(503, "{}"), Ok(200, "{}"));
        var runId = Guid.NewGuid();
        var http = Http(HttpVerb.Post, retry: true);

        foreach (var attempt in new[] { 1, 2 })
        {
            var (context, _, clock) = Context(http, attempt: attempt, runId: runId);
            await Step(client, clock).ExecuteAsync(context, CancellationToken.None);
        }

        var (other, _, otherClock) = Context(http, runId: Guid.NewGuid());
        await Step(client, otherClock).ExecuteAsync(other, CancellationToken.None);

        var keys = client.Sent.Select(s => s.Headers.Single(h => h.Name == "Idempotency-Key").Value).ToList();
        Assert.Equal(keys[0], keys[1]);
        Assert.NotEqual(keys[0], keys[2]);
        Assert.Null((await Run(http, new Client(Ok(503, "{}")))).Failure!.RetryLimit);
    }

    [Fact]
    public async Task Retry_after_sets_a_minimum_wait_and_a_huge_one_gives_up_instead_of_sleeping()
    {
        var clock = new FakeClock();
        var (context, _, _) = Context(Http());
        var wait = await Step(new Client(Ok(429, "{}", headers: ("Retry-After", "20"))), clock).ExecuteAsync(context, CancellationToken.None);
        Assert.Equal(clock.UtcNow.AddSeconds(20), wait!.Failure!.RetryAfterUtc);

        var giveUp = await Run(Http(), new Client(Ok(503, "{}", headers: ("Retry-After", "7200"))));
        Assert.Equal(0, giveUp.Failure!.RetryLimit);
        Assert.Null(giveUp.Failure.RetryAfterUtc);
    }

    // ---------- 3.6 mascaramento

    [Fact]
    public async Task A_server_that_echoes_the_secret_never_leaks_it_into_the_return_the_log_or_the_error()
    {
        var http = Http(HttpVerb.Get, "https://api.exemplo.com/x?k={segredos.API_TOKEN}", [new HttpPair("X-Api-Key", "abc123"), new HttpPair("Authorization", "Bearer {segredos.API_TOKEN}")]);
        var echo = Ok(200, $$"""{"recebido":"{{Token}}","nested":["{{Token}}"]}""", headers: [("X-Echo", Token)]);
        var (context, log, clock) = Context(http, fields: [new ReturnField("recebido", ReturnFieldType.Text)]);

        var outcome = await Step(new Client(echo), clock).ExecuteAsync(context, CancellationToken.None);
        await context.Log.FlushAsync();

        Assert.DoesNotContain(Token, outcome!.Output!.FieldsJson);
        Assert.DoesNotContain(Token, outcome.Output.Summary);
        Assert.Equal("••••", JsonDocument.Parse(outcome.Output.FieldsJson).RootElement.GetProperty("recebido").GetString());
        Assert.All(log.Entries, entry => Assert.DoesNotContain(Token, entry.PayloadJson));
        var request = log.Entries.Single(e => e.Type == "http-request").PayloadJson;
        Assert.Equal("https://api.exemplo.com/x?k=••••", JsonDocument.Parse(request).RootElement.GetProperty("url").GetString());
        Assert.DoesNotContain("abc123", request);

        var failing = await Step(new Client(HttpSendResult.Fail(HttpTransportError.Network, $"falha em https://x?k={Token}")), clock)
            .ExecuteAsync(Context(http).Context, CancellationToken.None);
        Assert.DoesNotContain(Token, failing!.Failure!.Message);
    }

    [Fact]
    public void Sensitive_header_names_follow_the_fixed_list_and_the_name_fragments()
    {
        foreach (var name in new[] { "Authorization", "proxy-authorization", "Cookie", "Set-Cookie", "X-Api-Key", "X-Auth-Token", "My-Secret-Thing", "Api-Key" })
            Assert.True(HttpHeaderPolicy.IsSensitive(name), name);
        foreach (var name in new[] { "Content-Type", "Accept", "User-Agent" })
            Assert.False(HttpHeaderPolicy.IsSensitive(name), name);
    }
}
