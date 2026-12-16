using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// Versão linear: segue a saída sem condição da etapa que acabou de rodar; sem saída, a execução está Concluída.
/// Condições, ramificações, atrasos e aprovações entram em add-cascade-flow.
/// </summary>
public class LinearNextStepResolver : INextStepResolver
{
    public NextAction Resolve(AutomationDocument definition, Run run)
    {
        var last = run.LastStepRun;
        var current = last is null ? null : RunFlow.FindStep(definition, last.StepKey);
        var link = current?.Links?.FirstOrDefault(l => l.Condition is null);

        if (link is null)
            return NextAction.Finish(run.HadOptionalFailure ? RunState.CompletedWithFailures : RunState.Completed);

        return NextAction.RunStep(link.To);
    }
}
