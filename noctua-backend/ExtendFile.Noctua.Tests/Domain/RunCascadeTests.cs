using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using static ExtendFile.Noctua.Tests.Support.RunTestData;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Aprovação, rejeição, expiração, refações, versões da saída e itens de repetição no agregado.</summary>
public class RunCascadeTests
{
    private static Run Awaiting()
    {
        var run = NewRun();
        ToAwaiting(run);
        run.ClearDomainEvents();
        return run;
    }

    // ---------- pedido de aprovação

    [Fact]
    public void Requesting_approval_parks_the_run_and_emits_the_pending_event_once()
    {
        var run = NewRun();
        run.Queue(Now);
        run.Start(Now);
        var step = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
        run.CompleteStep(step.Id, StepRunState.Succeeded, new StepOutput("ok"), null, Now);
        run.ClearDomainEvents();

        Assert.False(run.RequestApproval(step.Id, "plano", Now.AddHours(24), Now).IsError);

        Assert.Equal(RunState.AwaitingApproval, run.State);
        var pending = run.PendingApproval!;
        Assert.Equal(("pesquisa", "plano", Now.AddHours(24)), (pending.SourceStepKey, pending.NextStepKey, pending.ExpiresAtUtc));
        var requested = Assert.Single(run.DomainEvents.OfType<ApprovalRequested>());
        Assert.Equal("plano", requested.NextStepKey);
    }

    [Fact]
    public void Approving_goes_back_to_the_queue_for_the_next_step()
    {
        var run = Awaiting();

        Assert.False(run.Approve(null, Now.AddHours(1)).IsError);

        Assert.Equal(RunState.Queued, run.State);
        Assert.Equal("plano", run.NextStepKey);
        Assert.Null(run.PendingApproval);
        Assert.Equal(ApprovalDecision.Approved, run.Approvals.Single().Decision);
        Assert.Empty(run.OutputVersions);
    }

    [Fact]
    public void Approving_with_an_edit_keeps_the_original_and_the_edited_version_and_the_edited_one_wins()
    {
        var run = Awaiting();

        run.Approve(new StepOutput("plano corrigido", """{"plano":"novo"}"""), Now.AddHours(1));

        var versions = run.OutputVersions.OrderBy(v => v.Version).ToList();
        Assert.Equal([(1, false, "pesquisado"), (2, true, "plano corrigido")], versions.Select(v => (v.Version, v.Edited, v.Output.Summary)));
        Assert.Equal("plano corrigido", RunOutputs.Latest(run)["pesquisa"].Summary);
    }

    [Fact]
    public void Only_a_run_awaiting_approval_can_be_approved_or_rejected()
    {
        var running = InState(RunState.Running);

        Assert.Equal("Run.NotAwaitingApproval", running.Approve(null, Now).FirstError.Code);
        Assert.Equal("Run.NotAwaitingApproval", running.RejectAndEnd("x", Now).FirstError.Code);
        Assert.Equal("Run.NotAwaitingApproval", running.RejectAndRedo("x", 3, null, Now).FirstError.Code);
        Assert.Equal("Run.NotAwaitingApproval", running.ExpireApproval(Now).FirstError.Code);
    }

    // ---------- rejeição

    [Fact]
    public void Reject_and_end_finishes_rejected_with_the_reason()
    {
        var run = Awaiting();

        run.RejectAndEnd("fora do escopo", Now.AddHours(1));

        Assert.Equal(RunState.Rejected, run.State);
        Assert.Equal("fora do escopo", run.Reason);
        Assert.False(RunState.Rejected.CountsForFailureStreak());
    }

    [Fact]
    public void Reject_and_end_without_a_reason_still_records_one()
    {
        var run = Awaiting();

        run.RejectAndEnd("  ", Now);

        Assert.Equal("rejeitada pelo usuário", run.Reason);
    }

    [Fact]
    public void Redo_needs_a_comment()
    {
        var run = Awaiting();

        var result = run.RejectAndRedo("  ", 3, null, Now);

        Assert.Equal("comment", result.FirstError.Code);
        Assert.Equal(RunState.AwaitingApproval, run.State);
    }

    [Fact]
    public void Redo_requeues_the_previous_step_with_the_comment_and_a_fresh_attempt_count()
    {
        var run = Awaiting();

        Assert.False(run.RejectAndRedo("faltou o orçamento", 3, null, Now).IsError);

        Assert.Equal(RunState.Queued, run.State);
        Assert.Equal("pesquisa", run.NextStepKey);
        Assert.Equal(1, run.CurrentRevision("pesquisa", null));
        Assert.Equal(0, run.AttemptsFor("pesquisa", null));   // a refação recomeça a contagem de tentativas

        var redo = run.TakePendingRedo("pesquisa", null)!.Value;
        Assert.Equal(("pesquisado", "faltou o orçamento"), (redo.Previous!.Summary, redo.Comment));
        Assert.Null(run.TakePendingRedo("pesquisa", null));   // só a primeira passagem recebe o pedido
    }

    [Fact]
    public void Redo_is_limited_per_step_and_the_limit_is_a_conflict()
    {
        var run = Awaiting();

        for (var i = 0; i < 2; i++)
        {
            Assert.False(run.RejectAndRedo("de novo", 2, null, Now).IsError);
            run.Start(Now);
            var again = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
            run.CompleteStep(again.Id, StepRunState.Succeeded, new StepOutput("v" + i), null, Now);
            run.RequestApproval(again.Id, "plano", Now.AddHours(24), Now);
        }

        var third = run.RejectAndRedo("mais uma", 2, null, Now);

        Assert.Equal("Run.RedoLimitReached", third.FirstError.Code);
        Assert.Equal(ErrorOr.ErrorType.Conflict, third.FirstError.Type);
        Assert.Equal(RunState.AwaitingApproval, run.State);
        Assert.False(run.Approve(null, Now).IsError);   // o usuário ainda pode aprovar
    }

    [Fact]
    public void Every_version_of_the_output_stays_in_the_history_after_redos()
    {
        var run = Awaiting();
        run.RejectAndRedo("de novo", 3, null, Now);
        run.Start(Now);
        var again = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
        run.CompleteStep(again.Id, StepRunState.Succeeded, new StepOutput("segunda versão"), null, Now);

        var outputs = run.StepRuns.Where(s => s.StepKey == "pesquisa").Select(s => s.Output!.Summary);

        Assert.Equal(["pesquisado", "segunda versão"], outputs);
        Assert.Equal(1, again.Revision);
        Assert.Equal(1, again.Attempt);
    }

    // ---------- expiração

    [Fact]
    public void An_expired_approval_ends_the_run_as_expired_and_does_not_count_as_a_failure()
    {
        var run = Awaiting();

        run.ExpireApproval(Now.AddHours(24));

        Assert.Equal(RunState.Expired, run.State);
        Assert.Equal(ApprovalDecision.Expired, run.Approvals.Single().Decision);
        Assert.False(RunState.Expired.CountsForFailureStreak());
    }

    [Fact]
    public void The_expiring_warning_is_emitted_only_once()
    {
        var run = Awaiting();

        Assert.True(run.WarnApprovalExpiring(Now.AddHours(23)));
        Assert.False(run.WarnApprovalExpiring(Now.AddHours(23.5)));

        Assert.Single(run.DomainEvents.OfType<ApprovalExpiringSoon>());
    }

    // ---------- itens

    [Fact]
    public void Seven_items_with_a_maximum_of_five_leaves_two_not_processed_and_runs_one_at_a_time()
    {
        var run = InState(RunState.Running);

        run.BeginRepeat("implementar", Enumerable.Range(1, 7).Select(i => "feature " + i).ToList(), 5);

        Assert.Equal(("implementar", 0), (run.ActiveRepeatStepKey, run.NextItemIndex));
        Assert.Equal(1, run.ItemRuns.Count(i => i.State == ItemRunState.Running));
        Assert.Equal(4, run.ItemRuns.Count(i => i.State == ItemRunState.Pending));
        Assert.Equal([5, 6], run.ItemRuns.Where(i => i.State == ItemRunState.NotProcessed).Select(i => i.Index));

        var order = new List<int> { run.NextItemIndex!.Value };
        run.CompleteCurrentItem("ok", null);
        while (run.AdvanceItem())
        {
            order.Add(run.NextItemIndex!.Value);
            run.CompleteCurrentItem("ok", null);
        }

        Assert.Equal([0, 1, 2, 3, 4], order);
        Assert.Null(run.ActiveRepeatStepKey);
        Assert.Null(run.NextItemIndex);
    }

    [Fact]
    public void The_items_list_has_every_item_including_the_unprocessed_ones()
    {
        var run = InState(RunState.Running);
        run.BeginRepeat("implementar", ["a", "b", "c"], 2);
        run.CompleteCurrentItem("PR da a", """{"link_pr":"https://x/1"}""");
        run.AdvanceItem();
        run.FailCurrentItem("testes quebraram");
        run.AdvanceItem();

        var items = RunOutputs.Items(run, "implementar");

        Assert.Equal(3, items.Count);
        Assert.Equal(("sucesso", "PR da a"), (items[0]!["estado"]!.GetValue<string>(), items[0]!["resumo"]!.GetValue<string>()));
        Assert.Equal("https://x/1", items[0]!["campos"]!["link_pr"]!.GetValue<string>());
        Assert.Equal(("falha", "testes quebraram"), (items[1]!["estado"]!.GetValue<string>(), items[1]!["falha"]!.GetValue<string>()));
        Assert.Equal("nao_processado", items[2]!["estado"]!.GetValue<string>());
    }

    [Fact]
    public void The_items_list_only_reaches_the_next_steps_after_the_block_ends()
    {
        var run = InState(RunState.Running);
        run.BeginRepeat("implementar", ["a", "b"], 5);

        Assert.DoesNotContain("itens", RunOutputs.Latest(run).GetValueOrDefault("implementar")?.FieldsJson ?? "");

        run.CompleteCurrentItem("a", null);
        run.AdvanceItem();
        run.CompleteCurrentItem("b", null);
        run.AdvanceItem();

        Assert.Contains("\"itens\"", RunOutputs.Latest(run)["implementar"].FieldsJson);
    }

    [Fact]
    public void An_empty_list_opens_no_block()
    {
        var run = InState(RunState.Running);

        run.BeginRepeat("implementar", [], 5);

        Assert.Null(run.ActiveRepeatStepKey);
        Assert.Empty(run.ItemRuns);
    }
}
