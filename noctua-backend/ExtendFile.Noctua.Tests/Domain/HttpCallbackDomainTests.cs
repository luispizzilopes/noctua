using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using ExtendFile.Noctua.Tests.Support;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using static ExtendFile.Noctua.Tests.Support.RunTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;
using RunAggregate = ExtendFile.Noctua.Domain.Modules.Execution.Aggregates.Run;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Etapa HTTP com callback: definição, token derivado, validação do remetente e a espera do <c>Run</c> (RN-H29 a RN-H39).</summary>
public class HttpCallbackDomainTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;

    private static StepHttp Request(string body = """{"callback":"{callback.url}"}""", string url = "https://api.exemplo.com/jobs")
        => new(HttpVerb.Post, url, [], [], new HttpBody(HttpBodyKind.Json, body));

    private static StepCallback Callback(
        StepHttp? request = null, int deadline = 60, CallbackOnExpire onExpire = CallbackOnExpire.Expire, int maxExtensions = 3,
        IReadOnlyList<Condition>? failure = null, CallbackSender? sender = null)
        => new(request ?? Request(), deadline, onExpire, maxExtensions, failure ?? [], sender);

    private static StepDocument CallbackStep(string key = "relatorio", StepCallback? callback = null, IReadOnlyList<LinkDocument>? links = null)
        => Step(key, instruction: "", type: ActionType.HttpCallback, links: links) with { Callback = callback ?? Callback() };

    private static string[] SaveErrors(AutomationDocument document)
    {
        var result = AutomationAggregate.Create(document, Rules());
        return result.IsError ? result.Errors.Select(e => e.Code).ToArray() : [];
    }

    // ---------- 2.1 definição

    [Fact]
    public void A_valid_callback_step_is_saved_and_survives_the_document_round_trip()
    {
        var callback = Callback(deadline: 120, onExpire: CallbackOnExpire.Continue, maxExtensions: 5,
            failure: [Condition.OnField("corpo.status", ConditionOperator.Equals, "failed")],
            sender: new CallbackSender(CallbackSenderKind.HmacSha256, "X-Signature", "ASSINATURA"));

        var saved = Create(Doc(steps: [CallbackStep(callback: callback)])).ToDocument().Steps![0].Callback!;

        Assert.Equal(120, saved.DeadlineMinutes);
        Assert.Equal(CallbackOnExpire.Continue, saved.OnExpire);
        Assert.Equal(5, saved.MaxExtensions);
        Assert.Single(saved.FailureConditions);
        Assert.Equal(new CallbackSender(CallbackSenderKind.HmacSha256, "X-Signature", "ASSINATURA"), saved.Sender);
        Assert.True(saved.UsesCallbackMarker);
    }

    [Theory]
    [InlineData(45 * 24 * 60, 3, "steps[0].callback.deadlineMinutes")]
    [InlineData(0, 3, "steps[0].callback.deadlineMinutes")]
    [InlineData(60, 11, "steps[0].callback.maxExtensions")]
    [InlineData(60, -1, "steps[0].callback.maxExtensions")]
    public void A_deadline_above_30_days_and_extensions_outside_0_to_10_are_refused(int deadline, int extensions, string field)
        => Assert.Contains(field, SaveErrors(Doc(steps: [CallbackStep(callback: Callback(deadline: deadline, maxExtensions: extensions))])));

    [Theory]
    [InlineData(30 * 24 * 60, 0)]
    [InlineData(1, 10)]
    public void The_limits_themselves_are_accepted(int deadline, int extensions)
        => Assert.Empty(SaveErrors(Doc(steps: [CallbackStep(callback: Callback(deadline: deadline, maxExtensions: extensions))])));

    [Fact]
    public void A_natural_language_failure_condition_and_an_unknown_root_are_refused()
    {
        Assert.Contains("steps[0].callback.failure[0]", SaveErrors(Doc(steps: [CallbackStep(callback: Callback(failure: [Condition.Ask("Falhou?")]))])));
        Assert.Contains("steps[0].callback.failure[0]", SaveErrors(Doc(steps:
            [CallbackStep(callback: Callback(failure: [Condition.OnField("status", ConditionOperator.Equals, "x")]))])));
    }

    [Fact]
    public void A_failure_path_outside_the_declared_return_fields_is_refused()
    {
        var fields = new[] { new ReturnField("estado", ReturnFieldType.Text) };

        Assert.Contains("steps[0].callback.failure[0]", SaveErrors(Doc(steps:
            [CallbackStep(callback: Callback(failure: [Condition.OnField("corpo.estodo", ConditionOperator.Equals, "x")])) with { ReturnFields = fields }])));
        Assert.Empty(SaveErrors(Doc(steps:
            [CallbackStep(callback: Callback(failure: [Condition.OnField("corpo.estado", ConditionOperator.Equals, "x")])) with { ReturnFields = fields }])));
    }

    [Fact]
    public void A_sender_needs_a_header_name_and_a_secret_name_never_a_value()
    {
        Assert.Contains("steps[0].callback.sender.header", SaveErrors(Doc(steps:
            [CallbackStep(callback: Callback(sender: new CallbackSender(CallbackSenderKind.SharedSecret, "header inválido", "SEGREDO")))])));
        Assert.Contains("steps[0].callback.sender.secretName", SaveErrors(Doc(steps:
            [CallbackStep(callback: Callback(sender: new CallbackSender(CallbackSenderKind.SharedSecret, "X-Token", "valor-em-minusculas")))])));
    }

    [Fact]
    public void The_callback_marker_only_exists_in_the_own_step()
    {
        var other = Step("outra", instruction: "Use {callback.url}", type: ActionType.Free);

        Assert.Contains("steps[0]", SaveErrors(Doc(steps: [other])));
        Assert.Empty(SaveErrors(Doc(steps: [CallbackStep()])));
    }

    [Fact]
    public void A_callback_definition_on_another_action_type_is_refused()
        => Assert.Contains("steps[0].callback", SaveErrors(Doc(steps: [Step("livre", type: ActionType.Free) with { Callback = Callback() }])));

    [Fact]
    public void A_draft_without_url_saves_but_does_not_activate_and_the_claude_is_not_needed()
    {
        var draft = Create(Doc(steps: [CallbackStep(callback: Callback(request: Request(url: "")))]));

        var problems = draft.GetActivationProblems(Activation(claudeReady: false));

        Assert.Contains(problems, e => e.Code.Contains("callback.request.url"));
        Assert.DoesNotContain(problems, e => e.Code == "claude");
    }

    [Fact]
    public void A_missing_vault_secret_in_the_request_or_in_the_sender_blocks_activation()
    {
        var callback = Callback(
            request: new StepHttp(HttpVerb.Post, "https://api.exemplo.com/jobs", [new HttpPair("Authorization", "Bearer {segredos.API_TOKEN}")], []),
            sender: new CallbackSender(CallbackSenderKind.HmacSha256, "X-Signature", "ASSINATURA"));
        var draft = Create(Doc(steps: [CallbackStep(callback: callback)]));

        var problems = draft.GetActivationProblems(Activation(claudeReady: false));

        Assert.Contains(problems, e => e.Description.Contains("API_TOKEN"));
        Assert.Contains(problems, e => e.Description.Contains("ASSINATURA"));
    }

    [Fact]
    public void A_later_step_may_read_the_declared_and_the_standard_callback_fields_but_not_an_unknown_one()
    {
        var reads = Step("usa", instruction: "", type: ActionType.Http) with
        {
            Http = new StepHttp(HttpVerb.Get, "https://x.com/{etapas.relatorio.corpo.url}?quando={etapas.relatorio.recebido_em}", [], [])
        };
        var bad = reads with { Http = new StepHttp(HttpVerb.Get, "https://x.com/{etapas.relatorio.inexistente}", [], []) };
        var link = new[] { new LinkDocument("usa") };

        Assert.Empty(SaveErrors(Doc(steps: [CallbackStep(links: link), reads])));
        Assert.Contains("steps[1].http", SaveErrors(Doc(steps: [CallbackStep(links: link), bad])));
    }

    [Fact]
    public void The_callback_step_is_an_external_effect_and_follow_automatically_is_refused()
    {
        Assert.True(ApprovalPolicy.HasExternalEffect(ActionType.HttpCallback, PermissionSet.Blocked, false));

        var follow = new ApprovalPolicy(ExpiryAction.Continue, 2);
        var document = Doc(steps:
        [
            Step("pesquisa", links: [new LinkDocument("relatorio", RequiresApproval: true, ApprovalPolicy: follow)]),
            CallbackStep()
        ]);

        Assert.NotEmpty(SaveErrors(document));
    }

    [Fact]
    public void The_catalog_knows_the_type_without_permissions_or_workspace()
    {
        var profile = ActionTypeCatalog.Get(ActionType.HttpCallback);

        Assert.Equal(PermissionSet.Blocked, profile.Permissions);
        Assert.False(profile.RequiresRepository);
    }

    // ---------- 2.3 token

    [Fact]
    public void The_same_id_derives_the_same_token_and_another_id_derives_another()
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var id = Guid.NewGuid();

        var token = CallbackToken.Derive(key, id);

        Assert.Equal(token, CallbackToken.Derive(key, id));
        Assert.NotEqual(token, CallbackToken.Derive(key, Guid.NewGuid()));
        Assert.NotEqual(token, CallbackToken.Derive(RandomNumberGenerator.GetBytes(32), id));
        Assert.Equal(43, token.Length);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", token);
    }

    [Fact]
    public void The_hash_is_hexadecimal_stable_and_never_the_token()
    {
        var token = CallbackToken.Derive(RandomNumberGenerator.GetBytes(32), Guid.NewGuid());

        var hash = CallbackToken.Hash(token);

        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, CallbackToken.Hash(token));
        Assert.NotEqual(token, hash);
        Assert.NotEqual(hash, CallbackToken.Hash(token + "x"));
    }

    // ---------- 2.4 remetente

    private static string Sign(string secret, string body) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

    [Fact]
    public void A_correct_hmac_with_and_without_the_prefix_is_accepted_and_the_wrong_ones_are_not()
    {
        var sender = new CallbackSender(CallbackSenderKind.HmacSha256, "X-Signature", "S");
        var body = Encoding.UTF8.GetBytes("""{"ok":true}""");
        var signature = Sign("segredo", """{"ok":true}""");

        Assert.True(CallbackSignatureVerifier.Verify(sender, signature, body, "segredo"));
        Assert.True(CallbackSignatureVerifier.Verify(sender, $"sha256={signature}", body, "segredo"));
        Assert.True(CallbackSignatureVerifier.Verify(sender, $"SHA256={signature.ToUpperInvariant()}", body, "segredo"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, Sign("outro", """{"ok":true}"""), body, "segredo"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, signature, Encoding.UTF8.GetBytes("""{"ok":false}"""), "segredo"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, "não-é-hexadecimal", body, "segredo"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, null, body, "segredo"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, "", body, "segredo"));
    }

    [Fact]
    public void The_shared_secret_is_compared_exactly()
    {
        var sender = new CallbackSender(CallbackSenderKind.SharedSecret, "X-Token", "S");

        Assert.True(CallbackSignatureVerifier.Verify(sender, "abc123", [], "abc123"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, "abc124", [], "abc123"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, null, [], "abc123"));
        Assert.False(CallbackSignatureVerifier.Verify(sender, "abc123", [], ""));
    }

    // ---------- 2.2 / 2.3 espera do Run

    private static string HashOf(Guid id) => CallbackToken.Hash(CallbackToken.Derive(new byte[32], id));

    private static (RunAggregate Run, Guid StepRunId, string Hash) WaitingRun(StepCallback? callback = null)
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var step = run.BeginStep(Guid.NewGuid(), "relatorio", null, Now).Value;
        var wait = run.OpenCallbackWait(step, HashOf, callback ?? Callback(), Now).Value;
        var parked = run.WaitForCallback(step.Id, (callback ?? Callback()).Deadline, Now);
        Assert.False(parked.IsError);
        return (run, step.Id, wait.TokenHash);
    }

    [Fact]
    public void Accepting_the_initial_parks_the_run_with_the_reason_and_the_deadline_counted_from_the_acceptance()
    {
        var (run, _, _) = WaitingRun();

        Assert.Equal(RunState.Waiting, run.State);
        Assert.Equal(WaitReason.Callback, run.WaitReason);
        Assert.Equal(Now.AddMinutes(60), run.ResumeAtUtc);
        Assert.Equal(CallbackStatus.Pending, run.PendingCallbackWait!.Status);
        Assert.True(run.StepRuns.Single().IsOpen);
    }

    [Fact]
    public void The_same_step_item_and_revision_reuses_the_wait_and_so_the_token()
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var first = run.BeginStep(Guid.NewGuid(), "relatorio", null, Now).Value;
        var wait = run.OpenCallbackWait(first, HashOf, Callback(), Now).Value;
        run.CompleteStep(first.Id, StepRunState.Failed, null, new StepFailure(FailureKind.Temporary, "timeout"), Now);
        run.SetNextStep("relatorio", null);
        run.Queue(Now);
        run.Start(Now);

        var second = run.BeginStep(Guid.NewGuid(), "relatorio", null, Now).Value;
        var again = run.OpenCallbackWait(second, HashOf, Callback(), Now).Value;

        Assert.NotEqual(first.Id, second.Id);
        Assert.Same(wait, again);
        Assert.Equal(second.Id, again.StepRunId);
        Assert.Single(run.CallbackWaits);
    }

    [Fact]
    public void Consuming_resumes_the_run_once_and_the_second_call_is_rejected_generically()
    {
        var (run, _, hash) = WaitingRun();

        var first = run.ReceiveCallback(hash, """{"a":1}""", Now.AddMinutes(1));
        var second = run.ReceiveCallback(hash, """{"a":2}""", Now.AddMinutes(1));

        Assert.False(first.IsError);
        Assert.Equal(RunState.Queued, run.State);
        Assert.Equal(CallbackStatus.Consumed, run.CallbackWaits.Single().Status);
        Assert.Equal("""{"a":1}""", run.CallbackWaits.Single().PayloadJson);
        Assert.Equal(RunErrors.CallbackRejected, second.FirstError);
        Assert.Equal(RunErrors.CallbackRejected, run.ReceiveCallback("inexistente", "{}", Now).FirstError);
    }

    [Fact]
    public void An_expired_wait_no_longer_accepts_a_callback()
    {
        var (run, _, hash) = WaitingRun();

        var late = run.ReceiveCallback(hash, "{}", Now.AddMinutes(61));

        Assert.Equal(RunErrors.CallbackRejected, late.FirstError);
        Assert.Equal(RunState.Waiting, run.State);
    }

    [Fact]
    public void A_callback_before_the_initial_is_accepted_is_stored_and_the_acceptance_resumes_immediately()
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var step = run.BeginStep(Guid.NewGuid(), "relatorio", null, Now).Value;
        var wait = run.OpenCallbackWait(step, HashOf, Callback(), Now).Value;

        var received = run.ReceiveCallback(wait.TokenHash, """{"a":1}""", Now);

        Assert.False(received.IsError);
        Assert.Equal(RunState.Running, run.State);
        Assert.Equal(CallbackStatus.Consumed, wait.Status);

        run.WaitForCallback(step.Id, TimeSpan.FromMinutes(60), Now);
        Assert.Equal(RunState.Queued, run.State);
    }

    [Fact]
    public void A_refused_initial_cancels_the_wait_and_discards_what_arrived()
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var step = run.BeginStep(Guid.NewGuid(), "relatorio", null, Now).Value;
        var wait = run.OpenCallbackWait(step, HashOf, Callback(), Now).Value;
        run.ReceiveCallback(wait.TokenHash, """{"a":1}""", Now);

        run.CallbackStepFailed(step.Id, willRetry: false);

        Assert.Equal(CallbackStatus.Cancelled, wait.Status);
        Assert.Null(wait.PayloadJson);
        Assert.Equal(RunErrors.CallbackRejected, run.ReceiveCallback(wait.TokenHash, "{}", Now).FirstError);
    }

    [Fact]
    public void A_failure_with_a_retry_keeps_the_wait_pending_for_the_same_token()
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var step = run.BeginStep(Guid.NewGuid(), "relatorio", null, Now).Value;
        var wait = run.OpenCallbackWait(step, HashOf, Callback(), Now).Value;

        run.CallbackStepFailed(step.Id, willRetry: true);

        Assert.Equal(CallbackStatus.Pending, wait.Status);
    }

    [Fact]
    public void Cancelling_the_run_invalidates_the_token()
    {
        var (run, _, hash) = WaitingRun();

        run.Cancel("cancelada", Now.AddMinutes(1));

        Assert.Equal(CallbackStatus.Cancelled, run.CallbackWaits.Single().Status);
        Assert.Equal(RunErrors.CallbackRejected, run.ReceiveCallback(hash, "{}", Now.AddMinutes(2)).FirstError);
    }

    [Fact]
    public void Expiring_with_the_expire_action_ends_the_run_expired_and_with_follow_returns_it_to_the_queue()
    {
        var (expire, _, _) = WaitingRun(Callback(onExpire: CallbackOnExpire.Expire));
        var (follow, _, _) = WaitingRun(Callback(onExpire: CallbackOnExpire.Continue));

        Assert.False(expire.ExpireCallback(Now.AddMinutes(61)).IsError);
        Assert.False(follow.ExpireCallback(Now.AddMinutes(61)).IsError);

        Assert.Equal(RunState.Expired, expire.State);
        Assert.Contains("prazo do callback esgotado", expire.Reason);
        Assert.Equal(RunState.Queued, follow.State);
        Assert.Equal(CallbackStatus.Expired, follow.CallbackWaits.Single().Status);
        // A transição é única: o job rodando de novo não faz nada.
        Assert.True(expire.ExpireCallback(Now.AddMinutes(62)).IsError);
        Assert.True(follow.ExpireCallback(Now.AddMinutes(62)).IsError);
    }

    [Fact]
    public void Expiring_before_the_deadline_is_refused()
    {
        var (run, _, _) = WaitingRun();

        Assert.True(run.ExpireCallback(Now.AddMinutes(30)).IsError);
        Assert.Equal(RunState.Waiting, run.State);
    }

    [Fact]
    public void Extending_counts_from_now_when_the_deadline_passed_rearms_the_warning_and_stops_at_the_limit()
    {
        var (run, _, _) = WaitingRun(Callback(maxExtensions: 2));
        Assert.True(run.WarnCallbackExpiring(StepCallback.WarnBefore, Now.AddMinutes(10)));
        Assert.False(run.WarnCallbackExpiring(StepCallback.WarnBefore, Now.AddMinutes(11)));

        // O prazo (60 min) já passou: a prorrogação conta de agora.
        var late = Now.AddMinutes(90);
        Assert.False(run.ExtendCallback(TimeSpan.FromHours(2), late).IsError);
        var wait = run.PendingCallbackWait!;
        Assert.Equal(late.AddHours(2), wait.ExpiresAtUtc);
        Assert.Equal(wait.ExpiresAtUtc, run.ResumeAtUtc);
        Assert.Null(wait.WarnedAtUtc);
        Assert.False(run.ExtendCallback(TimeSpan.FromMinutes(5), late).IsError);

        var third = run.ExtendCallback(TimeSpan.FromMinutes(5), late);
        Assert.Equal("Run.CallbackExtensionLimitReached", third.FirstError.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31 * 24 * 60)]
    public void An_extension_outside_1_minute_to_30_days_is_refused(int minutes)
    {
        var (run, _, _) = WaitingRun();

        Assert.Equal(RunErrors.InvalidCallbackExtension, run.ExtendCallback(TimeSpan.FromMinutes(minutes), Now).FirstError);
    }

    [Fact]
    public void Extending_a_concluded_wait_is_refused()
    {
        var (run, _, hash) = WaitingRun();
        run.ReceiveCallback(hash, "{}", Now.AddMinutes(1));

        Assert.Equal(RunErrors.NotWaitingForCallback, run.ExtendCallback(TimeSpan.FromMinutes(5), Now.AddMinutes(2)).FirstError);
    }

    [Fact]
    public void A_manual_callback_needs_a_pending_accepted_wait_and_consumes_it_for_real()
    {
        var (run, stepRunId, hash) = WaitingRun();

        var manual = run.ReceiveManualCallback(stepRunId, """{"a":1}""", Now.AddMinutes(1), "usuário local");

        Assert.False(manual.IsError);
        var wait = run.CallbackWaits.Single();
        Assert.True(wait.ReceivedManually);
        Assert.Equal("usuário local", wait.ReceivedBy);
        Assert.Equal(RunErrors.CallbackRejected, run.ReceiveCallback(hash, "{}", Now.AddMinutes(2)).FirstError);
        Assert.Equal(RunErrors.NotWaitingForCallback, run.ReceiveManualCallback(stepRunId, "{}", Now.AddMinutes(2), "usuário local").FirstError);
    }

    [Fact]
    public void The_log_retention_erases_the_received_body_and_keeps_the_wait()
    {
        var (run, _, hash) = WaitingRun();
        run.ReceiveCallback(hash, """{"a":1}""", Now.AddMinutes(1));

        run.MarkLogPurged(Now.AddDays(91));

        Assert.Null(run.CallbackWaits.Single().PayloadJson);
        Assert.Equal(CallbackStatus.Consumed, run.CallbackWaits.Single().Status);
    }

    [Fact]
    public void The_failure_condition_reads_the_body_the_headers_and_the_query()
    {
        var callback = Callback(failure:
        [
            Condition.OnField("corpo.status", ConditionOperator.Equals, "failed"),
            Condition.OnField("cabecalhos.x-estado", ConditionOperator.Equals, "erro"),
            Condition.OnField("query.ok", ConditionOperator.Equals, "nao")
        ]);
        var headers = new Dictionary<string, string> { ["X-Estado"] = "erro" };
        var quiet = new CallbackPayload("{}", new Dictionary<string, string>(), new Dictionary<string, string>(), Now);

        Assert.True(CallbackEvaluator.Failed(callback, quiet, JsonNode.Parse("""{"status":"failed"}""")));
        Assert.True(CallbackEvaluator.Failed(callback, quiet with { Headers = headers }, JsonNode.Parse("{}")));
        Assert.True(CallbackEvaluator.Failed(callback, quiet with { Query = new Dictionary<string, string> { ["ok"] = "nao" } }, JsonNode.Parse("{}")));
        Assert.False(CallbackEvaluator.Failed(callback, quiet, JsonNode.Parse("""{"status":"ok"}""")));
        Assert.False(CallbackEvaluator.Failed(callback, quiet, null));
    }
}
