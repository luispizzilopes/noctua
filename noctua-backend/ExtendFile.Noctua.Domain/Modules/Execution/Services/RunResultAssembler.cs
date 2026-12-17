using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <summary>
/// Monta o <see cref="RunResult"/> de uma execução, pronta ou ainda em andamento (a entrega por tarefa o usa a cada passo).
/// Serviço de domínio puro. A duração é o tempo de relógio entre o início e o fim; o consumo soma todas as passagens.
/// </summary>
public static class RunResultAssembler
{
    public static RunResult Assemble(Run run, DateTime nowUtc)
    {
        // Passagens reaproveitadas de outra execução (RN-E08) não rodaram aqui: o resultado conta só o que esta fez.
        var stepRuns = run.StepRuns.Where(s => s.State != StepRunState.Reused).OrderBy(s => s.StartedAtUtc).ToList();

        var steps = stepRuns.Select(s => new ResultStep(
            s.StepKey, s.ItemIndex, s.Attempt, s.State, s.Output?.Summary, s.Details?.EffectiveModel,
            s.Details?.Usage?.DurationMs ?? 0, s.Details?.Usage, s.Failure?.Message)).ToList();

        var artifacts = new List<ResultArtifact>();
        foreach (var stepRun in stepRuns.Where(s => s.Details?.Artifacts is not null))
        {
            var found = stepRun.Details!.Artifacts!;
            artifacts.AddRange(found.Files.Select(f => new ResultArtifact(ResultArtifactKind.File, f, f, stepRun.StepKey, stepRun.ItemIndex)));
            artifacts.AddRange(found.Links.Select(l => new ResultArtifact(ResultArtifactKind.Link, l, l, stepRun.StepKey, stepRun.ItemIndex)));
            if (found.Branch is { } branch)
                artifacts.Add(new ResultArtifact(ResultArtifactKind.Branch, $"branch {branch}", branch, stepRun.StepKey, stepRun.ItemIndex));
            if (found.PullRequestUrl is { } pullRequest)
                artifacts.Add(new ResultArtifact(ResultArtifactKind.PullRequest, "PR", pullRequest, stepRun.StepKey, stepRun.ItemIndex));
        }

        var models = stepRuns.SelectMany(s => new[] { s.Details?.SwitchedFromModel, s.Details?.EffectiveModel })
            .Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => m!).Distinct().ToList();

        var usages = stepRuns.Select(s => s.Details?.Usage).Where(u => u is not null).Select(u => u!).ToList();
        StepUsage? total = usages.Count == 0
            ? null
            : new StepUsage(
                usages.Sum(u => u.DurationMs), usages.Sum(u => u.InputTokens), usages.Sum(u => u.OutputTokens),
                usages.Sum(u => u.CacheReadTokens), usages.Sum(u => u.CacheCreationTokens),
                usages.Any(u => u.CostUsd is not null) ? usages.Sum(u => u.CostUsd ?? 0) : null);

        var blocked = stepRuns.SelectMany(s => (s.Details?.BlockedActions ?? [])
            .Select(b => new ResultBlockedAction(s.StepKey, b.Tool, b.Target))).ToList();

        var unprocessed = run.ItemRuns.Where(i => i.State == ItemRunState.NotProcessed)
            .OrderBy(i => i.RepeatStepKey).ThenBy(i => i.Index)
            .Select(i => new ResultUnprocessedItem(i.RepeatStepKey, i.Index, i.Value)).ToList();

        var finished = run.FinishedAtUtc;
        var duration = run.StartedAtUtc is { } start ? (long)((finished ?? nowUtc) - start).TotalMilliseconds : 0;

        return new RunResult(
            run.State, run.Reason, run.IsTest, run.WasDelayed, run.WasUnrestricted, run.StartedAtUtc, finished,
            Math.Max(0, duration), steps, artifacts, models, total, blocked, unprocessed, run.DeliveryWarnings);
    }
}
