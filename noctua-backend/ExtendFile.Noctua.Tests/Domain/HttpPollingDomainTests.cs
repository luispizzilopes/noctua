using System.Text.Json.Nodes;
using ExtendFile.Noctua.Tests.Support;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Entities;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using static ExtendFile.Noctua.Tests.Support.RunTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;
using RunAggregate = ExtendFile.Noctua.Domain.Modules.Execution.Aggregates.Run;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Etapa HTTP com polling: definição, avaliação das consultas, espera e retomada atômica (RN-H16 a RN-H25).</summary>
public class HttpPollingDomainTests
{
    private static readonly DateTime Now = FakeClock.DefaultNow;

    private static StepHttp Request(string url = "https://api.exemplo.com/jobs/1") => new(HttpVerb.Get, url, [], []);

    private static Condition Field(string field, ConditionOperator op, string value) => Condition.OnField(field, op, value);

    private static StepPolling Polling(
        IReadOnlyList<Condition>? success = null, IReadOnlyList<Condition>? failure = null, StepHttp? initial = null, StepHttp? poll = null,
        int interval = 30, PollBackoff backoff = PollBackoff.Fixed, int deadline = 60, int maxAttempts = 200, int maxFailures = 5)
        => new(initial, poll ?? Request(), success ?? [Field("corpo.status", ConditionOperator.Equals, "done")], failure ?? [], interval, backoff,
            deadline, maxAttempts, maxFailures);

    private static StepDocument PollingStep(string key = "espera", StepPolling? polling = null, IReadOnlyList<LinkDocument>? links = null)
        => Step(key, instruction: "", type: ActionType.HttpPolling, links: links) with { Polling = polling ?? Polling() };

    private static string[] SaveErrors(AutomationDocument document)
    {
        var result = AutomationAggregate.Create(document, Rules());
        return result.IsError ? result.Errors.Select(e => e.Code).ToArray() : [];
    }

    // ---------- 2.1 definição

    [Fact]
    public void A_valid_polling_step_is_saved_and_survives_the_document_round_trip()
    {
        var polling = Polling(initial: new StepHttp(HttpVerb.Post, "https://api.exemplo.com/jobs", [], []),
            poll: Request("https://api.exemplo.com/jobs/{requisicao.corpo.id}"), failure: [Field("corpo.status", ConditionOperator.Equals, "failed")],
            interval: 10, backoff: PollBackoff.Exponential, deadline: 120, maxAttempts: 50, maxFailures: 3);

        var saved = Create(Doc(steps: [PollingStep(polling: polling)])).ToDocument().Steps![0].Polling!;

        Assert.Equal(10, saved.IntervalSeconds);
        Assert.Equal(PollBackoff.Exponential, saved.Backoff);
        Assert.Equal(120, saved.DeadlineMinutes);
        Assert.Equal(50, saved.MaxAttempts);
        Assert.Equal(3, saved.MaxConsecutiveFailures);
        Assert.Equal("https://api.exemplo.com/jobs/{requisicao.corpo.id}", saved.Poll.Url);
        Assert.NotNull(saved.Initial);
        Assert.Single(saved.Failure);
    }

    [Theory]
    [InlineData(2, 60, 200, "steps[0].polling.intervalSeconds")]
    [InlineData(5000, 60, 200, "steps[0].polling.intervalSeconds")]
    [InlineData(30, 10 * 24 * 60, 200, "steps[0].polling.deadlineMinutes")]
    [InlineData(30, 60, 1001, "steps[0].polling.maxAttempts")]
    public void Limits_outside_the_allowed_range_are_refused(int interval, int deadline, int attempts, string field)
        => Assert.Contains(field, SaveErrors(Doc(steps: [PollingStep(polling: Polling(interval: interval, deadline: deadline, maxAttempts: attempts))])));

    [Theory]
    [InlineData(5, 7 * 24 * 60, 1000)]
    [InlineData(3600, 1, 1)]
    public void The_limits_themselves_are_accepted(int interval, int deadline, int attempts)
        => Assert.Empty(SaveErrors(Doc(steps: [PollingStep(polling: Polling(interval: interval, deadline: deadline, maxAttempts: attempts))])));

    [Fact]
    public void A_natural_language_condition_is_refused()
        => Assert.Contains("steps[0].polling.success[0]", SaveErrors(Doc(steps: [PollingStep(polling: Polling(success: [Condition.Ask("Terminou?")]))])));

    [Fact]
    public void A_condition_path_outside_the_declared_return_fields_is_refused_and_a_declared_one_is_accepted()
    {
        var fields = new[] { new ReturnField("estado", ReturnFieldType.Text) };

        Assert.Contains("steps[0].polling.success[0]", SaveErrors(Doc(steps:
            [PollingStep(polling: Polling(success: [Field("corpo.estodo", ConditionOperator.Equals, "done")])) with { ReturnFields = fields }])));
        Assert.Empty(SaveErrors(Doc(steps:
            [PollingStep(polling: Polling(success: [Field("corpo.estado", ConditionOperator.Equals, "done")])) with { ReturnFields = fields }])));
        // Sem campos declarados, qualquer caminho do corpo vale.
        Assert.Empty(SaveErrors(Doc(steps: [PollingStep(polling: Polling(success: [Field("corpo.qualquer", ConditionOperator.Equals, "x")]))])));
    }

    [Fact]
    public void A_condition_on_an_unknown_root_is_refused()
        => Assert.Contains("steps[0].polling.success[0]", SaveErrors(Doc(steps: [PollingStep(polling: Polling(success: [Field("resultado", ConditionOperator.Equals, "x")]))])));

    [Fact]
    public void The_request_marker_needs_an_initial_request_and_is_refused_in_it()
    {
        Assert.Contains("steps[0].polling.poll", SaveErrors(Doc(steps: [PollingStep(polling: Polling(poll: Request("https://x.com/{requisicao.corpo.id}")))])));
        Assert.Contains("steps[0].polling.initial", SaveErrors(Doc(steps:
            [PollingStep(polling: Polling(initial: Request("https://x.com/{requisicao.corpo.id}")))])));
    }

    [Fact]
    public void A_draft_without_success_condition_saves_but_does_not_activate()
    {
        var draft = Create(Doc(steps: [PollingStep(polling: Polling(success: []))]));

        var problems = draft.GetActivationProblems(Activation(claudeReady: false));

        Assert.Contains(problems, e => e.Code.Contains("polling.success"));
    }

    [Fact]
    public void Polling_is_an_external_effect_and_follow_automatically_is_refused()
    {
        Assert.True(ApprovalPolicy.HasExternalEffect(ActionType.HttpPolling, PermissionSet.Blocked, false));

        var follow = new ApprovalPolicy(ExpiryAction.Continue, 2);
        var document = Doc(steps:
        [
            Step("pesquisa", links: [new LinkDocument("espera", RequiresApproval: true, ApprovalPolicy: follow)]),
            PollingStep()
        ]);

        Assert.Contains("steps[0].links[0].approvalPolicy.onExpire", SaveErrors(document));
    }

    [Fact]
    public void A_later_step_can_read_the_polling_result_but_not_the_initial_response()
    {
        var reads = Step("usar", instruction: "Use {etapas.espera.corpo.url}", type: ActionType.Free);
        Assert.Empty(SaveErrors(Doc(steps: [PollingStep("espera", links: [new LinkDocument("usar")]), reads])));

        var readsInitial = Step("usar", instruction: "Use {etapas.espera.requisicao.corpo.id}", type: ActionType.Free);
        var result = AutomationAggregate.Create(Doc(steps: [PollingStep("espera", links: [new LinkDocument("usar")]), readsInitial]), Rules());
        Assert.True(result.IsError);
        Assert.Contains(result.Errors, e => e.Description.Contains("não faz parte do retorno"));
    }

    // ---------- 2.2 PollEvaluator

    private static PollResponse Response(int status, string? json = null, params (string, string)[] headers)
        => new(status, headers.ToDictionary(h => h.Item1, h => h.Item2), json is null ? null : JsonNode.Parse(json));

    public static TheoryData<int, string?, PollDecision> Decisions => new()
    {
        { 200, """{"status":"done"}""", PollDecision.Success },
        { 200, """{"status":"running"}""", PollDecision.Continue },
        { 200, """{"status":"failed"}""", PollDecision.Failure },
        { 200, null, PollDecision.Continue },                       // sem corpo: campo ausente é falso
        { 200, """{"outro":1}""", PollDecision.Continue },          // campo ausente é falso, nunca erro
        { 200, "\"texto\"", PollDecision.Continue },                // corpo que não é objeto
    };

    [Theory]
    [MemberData(nameof(Decisions))]
    public void Decision_follows_failure_then_success_then_continue(int status, string? body, PollDecision expected)
    {
        var polling = Polling(failure: [Field("corpo.status", ConditionOperator.Equals, "failed")]);

        Assert.Equal(expected, PollEvaluator.Decide(polling, Response(status, body)));
    }

    [Fact]
    public void Failure_wins_when_both_conditions_hold()
    {
        var polling = Polling(success: [Field("status", ConditionOperator.Equals, "200")], failure: [Field("corpo.erro", ConditionOperator.IsNotEmpty, "")]);

        Assert.Equal(PollDecision.Failure, PollEvaluator.Decide(polling, Response(200, """{"erro":"sem cota"}""")));
    }

    [Fact]
    public void Success_conditions_hold_together_and_failure_conditions_hold_alone()
    {
        var polling = Polling(
            success: [Field("corpo.a", ConditionOperator.Equals, "1"), Field("corpo.b", ConditionOperator.Equals, "2")],
            failure: [Field("status", ConditionOperator.GreaterThanOrEqual, "400"), Field("corpo.x", ConditionOperator.Equals, "1")]);

        Assert.Equal(PollDecision.Continue, PollEvaluator.Decide(polling, Response(200, """{"a":1}""")));
        Assert.Equal(PollDecision.Success, PollEvaluator.Decide(polling, Response(200, """{"a":1,"b":2}""")));
        Assert.Equal(PollDecision.Failure, PollEvaluator.Decide(polling, Response(200, """{"x":1}""")));
    }

    [Fact]
    public void Conditions_read_headers_and_array_positions_without_caring_about_case()
    {
        var polling = Polling(success: [Field("cabecalhos.X-State", ConditionOperator.Equals, "ok"), Field("corpo.itens.1.nome", ConditionOperator.Equals, "b")]);

        Assert.Equal(PollDecision.Success, PollEvaluator.Decide(polling, Response(200, """{"itens":[{"nome":"a"},{"nome":"b"}]}""", ("x-state", "ok"))));
    }

    [Theory]
    [InlineData(PollBackoff.Fixed, 1, 30)]
    [InlineData(PollBackoff.Fixed, 7, 30)]
    [InlineData(PollBackoff.Exponential, 1, 30)]
    [InlineData(PollBackoff.Exponential, 2, 60)]
    [InlineData(PollBackoff.Exponential, 3, 120)]
    [InlineData(PollBackoff.Exponential, 4, 240)]
    [InlineData(PollBackoff.Exponential, 5, 480)]
    [InlineData(PollBackoff.Exponential, 6, 600)]     // teto de 10 min
    [InlineData(PollBackoff.Exponential, 40, 600)]
    public void Delay_grows_only_with_exponential_backoff_and_stops_at_the_ceiling(PollBackoff backoff, int attempts, int seconds)
        => Assert.Equal(TimeSpan.FromSeconds(seconds), PollEvaluator.NextDelay(Polling(backoff: backoff), attempts));

    [Fact]
    public void Retry_after_only_lengthens_the_wait()
    {
        var polling = Polling();

        Assert.Equal(TimeSpan.FromSeconds(120), PollEvaluator.NextDelay(polling, 1, TimeSpan.FromSeconds(120)));
        Assert.Equal(TimeSpan.FromSeconds(30), PollEvaluator.NextDelay(polling, 1, TimeSpan.FromSeconds(3)));
    }

    // ---------- 2.3 / 2.4 espera e retomada do Run

    private static (RunAggregate Run, Guid StepRunId) PollingRun()
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var step = run.BeginStep(Guid.NewGuid(), "espera", null, Now).Value;
        var state = PollState.Start with { Phase = PollPhase.Polling, Attempts = 1, DeadlineAtUtc = Now.AddHours(1), LastPollEndedAtUtc = Now };
        var wait = run.WaitForPoll(step.Id, new PollReport(state, new PollAttemptRecord(Now, 40, 200, PollAttemptResult.NoDecision, "200: {}")), Now.AddSeconds(30), Now);
        Assert.False(wait.IsError);
        return (run, step.Id);
    }

    [Fact]
    public void Waiting_for_a_poll_parks_the_run_with_the_reason_and_records_the_attempt()
    {
        var (run, stepRunId) = PollingRun();

        Assert.Equal(RunState.Waiting, run.State);
        Assert.Equal(WaitReason.Polling, run.WaitReason);
        Assert.Equal(Now.AddSeconds(30), run.ResumeAtUtc);
        var attempt = Assert.Single(run.PollAttempts);
        Assert.Equal(1, attempt.Number);
        Assert.Equal(stepRunId, attempt.StepRunId);
        Assert.False(run.StepRuns.Single().Poll!.InFlight);
        Assert.True(run.StepRuns.Single().IsOpen);
    }

    [Fact]
    public void Resuming_goes_back_to_the_queue_once_and_the_second_resumption_is_refused()
    {
        var (run, _) = PollingRun();

        Assert.False(run.ResumePoll(Now.AddSeconds(31), false, null, TimeSpan.FromSeconds(5)).IsError);
        Assert.Equal(RunState.Queued, run.State);
        Assert.Null(run.WaitReason);

        var second = run.ResumePoll(Now.AddSeconds(31), false, null, TimeSpan.FromSeconds(5));
        Assert.True(second.IsError);
        Assert.Equal("Run.PollInFlight", second.FirstError.Code);
    }

    [Fact]
    public void The_next_pass_reuses_the_same_step_run_and_marks_it_in_flight()
    {
        var (run, stepRunId) = PollingRun();
        run.ResumePoll(Now.AddSeconds(31), false, null, TimeSpan.FromSeconds(5));
        run.Start(Now.AddSeconds(31));

        var again = run.BeginStep(Guid.NewGuid(), "espera", null, Now.AddSeconds(31)).Value;

        Assert.Equal(stepRunId, again.Id);
        Assert.Single(run.StepRuns);
        Assert.True(again.Poll!.InFlight);
        Assert.Equal(1, again.Attempt);
    }

    [Theory]
    [InlineData(2, false)]    // a última consulta terminou há menos que o intervalo mínimo
    [InlineData(6, true)]
    public void Poll_now_is_refused_when_the_last_poll_ended_less_than_the_minimum_interval_ago(int secondsAfter, bool allowed)
    {
        var (run, _) = PollingRun();

        var result = run.ResumePoll(Now.AddSeconds(secondsAfter), manual: true, "usuário local", TimeSpan.FromSeconds(5));

        Assert.Equal(allowed, !result.IsError);
        if (!allowed)
            Assert.Equal("Run.PollTooSoon", result.FirstError.Code);
    }

    [Fact]
    public void A_manual_poll_is_recorded_as_manual_with_the_user_and_counts_in_the_total()
    {
        var (run, stepRunId) = PollingRun();
        run.ResumePoll(Now.AddSeconds(10), manual: true, "usuário local", TimeSpan.FromSeconds(5));
        run.Start(Now.AddSeconds(10));
        run.BeginStep(Guid.NewGuid(), "espera", null, Now.AddSeconds(10));

        var state = run.StepRuns.Single().Poll! with { Attempts = 2, LastPollEndedAtUtc = Now.AddSeconds(11) };
        run.WaitForPoll(stepRunId, new PollReport(state, new PollAttemptRecord(Now.AddSeconds(10), 30, 200, PollAttemptResult.NoDecision, "200")),
            Now.AddSeconds(41), Now.AddSeconds(11));

        var manual = run.PollAttempts.Single(a => a.Number == 2);
        Assert.True(manual.Manual);
        Assert.Equal("usuário local", manual.ManualBy);
        Assert.False(run.PollAttempts.Single(a => a.Number == 1).Manual);
        Assert.False(run.StepRuns.Single().Poll!.ManualPending);
    }

    [Fact]
    public void Only_the_last_fifty_attempts_and_the_successful_one_are_kept_and_the_rest_is_counted()
    {
        var (run, stepRunId) = PollingRun();
        for (var number = 2; number <= 120; number++)
        {
            var state = run.StepRuns.Single().Poll! with { Attempts = number, LastPollEndedAtUtc = Now };
            var result = number == 3 ? PollAttemptResult.Success : PollAttemptResult.NoDecision;
            run.RecordPoll(stepRunId, new PollReport(state, new PollAttemptRecord(Now, 1, 200, result, "x")), Now);
        }

        var numbers = run.PollAttempts.Select(a => a.Number).Order().ToList();
        Assert.Equal(51, numbers.Count);
        Assert.Equal(3, numbers[0]);                               // a que satisfez a condição fica
        Assert.Equal(Enumerable.Range(71, 50), numbers.Skip(1));   // as 50 últimas
        Assert.Equal(69, run.StepRuns.Single().Poll!.AttemptsPruned);
    }

    [Fact]
    public void An_interrupted_poll_counts_as_a_consecutive_failure_and_schedules_the_next_without_a_retry()
    {
        var (run, stepRunId) = PollingRun();
        run.ResumePoll(Now.AddSeconds(31), false, null, TimeSpan.FromSeconds(5));
        run.Start(Now.AddSeconds(31));
        run.BeginStep(Guid.NewGuid(), "espera", null, Now.AddSeconds(31));

        var result = run.MarkInterrupted(canRetry: false, Now.AddSeconds(40));

        Assert.False(result.IsError);
        Assert.Equal(RunState.Waiting, run.State);
        Assert.Equal(WaitReason.Polling, run.WaitReason);
        var poll = run.StepRuns.Single().Poll!;
        Assert.Equal(1, poll.ConsecutiveFailures);
        Assert.False(poll.InFlight);
        Assert.Equal(PollAttemptResult.Error, run.PollAttempts.Last().Result);
        Assert.Equal(stepRunId, run.StepRuns.Single().Id);
    }

    [Fact]
    public void Cancelling_a_waiting_poll_closes_the_open_step()
    {
        var (run, _) = PollingRun();

        run.Cancel("cancelada pelo usuário", Now.AddMinutes(1));

        Assert.Equal(RunState.Cancelled, run.State);
        Assert.Equal(StepRunState.Cancelled, run.StepRuns.Single().State);
    }

    [Fact]
    public void Expiring_a_poll_ends_the_run_as_expired_only_while_running()
    {
        var (run, _) = PollingRun();
        Assert.True(run.ExpirePoll("prazo", Now).IsError);

        run.ResumePoll(Now.AddSeconds(31), false, null, TimeSpan.FromSeconds(5));
        run.Start(Now.AddSeconds(31));
        Assert.False(run.ExpirePoll("prazo da espera esgotado", Now.AddSeconds(31)).IsError);
        Assert.Equal(RunState.Expired, run.State);
    }
}
