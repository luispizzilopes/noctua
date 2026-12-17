using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// Executor de etapas dos testes do motor: nunca chama o Claude. Por padrão toda etapa dá certo com "ok &lt;chave&gt;";
/// cada chave pode ter resultados em sequência, e <see cref="Hold"/> prende a etapa até ser liberada ou cancelada.
/// </summary>
public sealed class FakeStepExecutor : IStepExecutor
{
    private readonly object _gate = new();
    private readonly List<StepExecutionRequest> _calls = [];
    private readonly Dictionary<string, Queue<StepOutcome>> _script = [];
    private readonly Dictionary<string, TaskCompletionSource> _holds = [];
    private int _running;

    private readonly HashSet<string> _throwing = [];

    public int MaxConcurrent { get; private set; }

    /// <summary>Quantas etapas estão rodando agora.</summary>
    public int Running
    {
        get { lock (_gate) return _running; }
    }

    /// <summary>Tokens recebidos, para conferir que o cancelamento chegou ao executor.</summary>
    public List<CancellationToken> Tokens { get; } = [];

    public IReadOnlyList<StepExecutionRequest> Calls
    {
        get { lock (_gate) return _calls.ToList(); }
    }

    public IReadOnlyList<string> CalledKeys => Calls.Select(c => c.Step.Key).ToList();

    /// <summary>Resultados da próxima(s) vez(es) que a etapa rodar; acabados, volta ao padrão.</summary>
    public void Script(string stepKey, params StepOutcome[] outcomes)
    {
        lock (_gate)
            _script[stepKey] = new Queue<StepOutcome>(outcomes);
    }

    /// <summary>A etapa lança uma exceção inesperada em vez de devolver um resultado.</summary>
    public void ThrowOn(string stepKey)
    {
        lock (_gate)
            _throwing.Add(stepKey);
    }

    /// <summary>A etapa só termina quando <see cref="Release"/> for chamado (ou quando for cancelada).</summary>
    public void Hold(string stepKey)
    {
        lock (_gate)
            _holds[stepKey] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void Release(string stepKey)
    {
        lock (_gate)
        {
            if (_holds.Remove(stepKey, out var hold))
                hold.TrySetResult();
        }
    }

    public async Task<StepOutcome> ExecuteAsync(StepExecutionRequest request, CancellationToken cancellationToken)
    {
        TaskCompletionSource? hold;
        lock (_gate)
        {
            _calls.Add(request);
            Tokens.Add(cancellationToken);
            _running++;
            MaxConcurrent = Math.Max(MaxConcurrent, _running);
            _holds.TryGetValue(request.Step.Key, out hold);
            if (_throwing.Contains(request.Step.Key))
                throw new InvalidOperationException("falha inesperada do executor");
        }

        try
        {
            if (hold is not null)
            {
                try
                {
                    await hold.Task.WaitAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return StepOutcome.Cancelled([$"arquivo-parcial-{request.Step.Key}.md", "branch noctua/parcial"]);
                }
            }

            lock (_gate)
            {
                if (_script.TryGetValue(request.Step.Key, out var queue) && queue.Count > 0)
                    return queue.Dequeue();
            }

            return StepOutcome.Succeeded(new StepOutput($"ok {request.Step.Key}"));
        }
        finally
        {
            lock (_gate)
                _running--;
        }
    }

    /// <summary>Espera (sem prender a suíte) até a etapa começar a rodar.</summary>
    public Task<bool> WaitForCallAsync(string stepKey, int count = 1)
        => ClaudeTestKit.WaitUntilAsync(() => Calls.Count(c => c.Step.Key == stepKey) >= count);
}

/// <summary>Resolvedor dos testes: o de verdade, com possibilidade de forçar uma espera ou aprovação depois de uma etapa.</summary>
public sealed class ScriptedNextStepResolver : INextStepResolver
{
    private readonly NextStepResolver _linear = new();

    /// <summary>Depois dessa etapa, estaciona a execução até o horário e então roda a etapa seguinte.</summary>
    public (string AfterStep, TimeSpan Delay)? WaitAfter { get; set; }

    public NextAction Resolve(ExtendFile.Noctua.Domain.Modules.Automation.Documents.AutomationDocument definition,
        ExtendFile.Noctua.Domain.Modules.Execution.Aggregates.Run run, NextStepContext context)
    {
        var next = _linear.Resolve(definition, run, context);
        if (WaitAfter is { } wait && run.LastStepRun?.StepKey == wait.AfterStep && next.Kind == NextActionKind.RunStep)
            return NextAction.Wait(next.StepKey!, run.LastStepRun.FinishedAtUtc!.Value + wait.Delay);

        return next;
    }
}
