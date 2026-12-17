using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Execuções para os testes de domínio, já em cada estado do diagrama.</summary>
public static class RunTestData
{
    public static readonly DateTime Now = FakeClock.DefaultNow;

    public static Run NewRun(
        AutomationPriority priority = AutomationPriority.Normal, bool isTest = false, DateTime? scheduledAt = null, Guid? workspaceId = null)
    {
        var run = Run.Create(Guid.NewGuid(), "Novas features", 1, null, TriggerKind.Manual, isTest, priority,
            scheduledAt ?? Now, null, "pesquisa", workspaceId, Now);
        run.ClearDomainEvents();
        return run;
    }

    public static Run InState(RunState state)
    {
        var run = NewRun();
        switch (state)
        {
            case RunState.Scheduled: break;
            case RunState.Queued: Ok(run.Queue(Now)); break;
            case RunState.Running: ToRunning(run); break;
            case RunState.Waiting: ToRunning(run); Ok(run.WaitUntil(Now.AddHours(1), Now)); break;
            case RunState.AwaitingApproval: ToAwaiting(run); break;
            case RunState.Completed or RunState.CompletedWithoutAction or RunState.CompletedWithFailures:
                ToRunning(run); Ok(run.Finish(state, null, Now)); break;
            case RunState.Failed: ToRunning(run); Ok(run.Finish(RunState.Failed, "erro", Now)); break;
            case RunState.Rejected or RunState.Expired:
                ToAwaiting(run); Ok(run.Finish(state, null, Now)); break;
            case RunState.Cancelled: Ok(run.Cancel("teste", Now)); break;
            case RunState.Skipped: Ok(run.Skip("teste", Now)); break;
        }

        run.ClearDomainEvents();
        return run;
    }

    /// <summary>Em andamento, com a etapa "pesquisa" concluída e a aprovação do "plano" pendente (prazo de 24 h).</summary>
    public static void ToAwaiting(Run run)
    {
        ToRunning(run);
        var step = run.BeginStep(Guid.NewGuid(), "pesquisa", null, Now).Value;
        Ok(run.CompleteStep(step.Id, StepRunState.Succeeded, new ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects.StepOutput("pesquisado"), null, Now));
        run.SetNextStep("plano", null);
        Ok(run.RequestApproval(step.Id, "plano", Now.AddHours(24), Now));
    }

    private static void ToRunning(Run run)
    {
        Ok(run.Queue(Now));
        Ok(run.Start(Now));
    }

    private static void Ok(ErrorOr.ErrorOr<ErrorOr.Success> result)
        => Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
}
