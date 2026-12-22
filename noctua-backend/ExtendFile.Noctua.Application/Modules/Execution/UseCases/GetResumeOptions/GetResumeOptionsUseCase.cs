using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetResumeOptions;

/// <summary>
/// As etapas a partir das quais uma execução terminada pode ser retomada, cada uma com o que seria reaproveitado e o que as
/// etapas reaproveitadas já fizeram fora do Noctua (RN-E12, RN-E14). Lê só a execução e a versão da automação que ela usa.
/// </summary>
public class GetResumeOptionsUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly RunDefinitionLoader _definitions;

    public GetResumeOptionsUseCase(IUnitOfWork unitOfWork, RunDefinitionLoader definitions)
    {
        _unitOfWork = unitOfWork;
        _definitions = definitions;
    }

    public async Task<ErrorOr<ResumeOptionsResponse>> ExecuteAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;
        if (!run.IsFinal)
            return RunErrors.NotFinal;

        var definition = await _definitions.LoadAsync(run, cancellationToken);
        if (definition.IsError)
            return definition.Errors;

        string NameOf(string key) => RunFlow.FindStep(definition.Value, key)?.Name ?? key;

        var options = new List<ResumeStepOptionResponse>();
        foreach (var key in RunResume.TraveledPath(run))
        {
            // Uma etapa que a versão da automação já não tem não pode ser retomada.
            if (RunFlow.FindStep(definition.Value, key) is null)
                continue;

            var plan = RunResume.Plan(run, definition.Value, key);
            if (plan.IsError)
                continue;

            var last = run.StepRuns.Where(s => s.StepKey == key).OrderBy(s => s.StartedAtUtc).Last();
            var reused = plan.Value.ReusedStepRuns;
            options.Add(new ResumeStepOptionResponse(
                key, NameOf(key), last.State, plan.Value.InsideRepeat, plan.Value.StartStepKey, NameOf(plan.Value.StartStepKey),
                plan.Value.ReusedStepKeys, reused.Count == 0 ? null : reused.Max(r => r.Source.FinishedAtUtc ?? r.Source.StartedAtUtc),
                Effects(reused, NameOf), PollingWarning(definition.Value, plan.Value.StartStepKey)));
        }

        return new ResumeOptionsResponse(run.Id, run.AutomationVersion, options);
    }

    private static string? PollingWarning(AutomationDocument definition, string startStepKey)
        => RunFlow.FindStep(definition, startStepKey) switch
        {
            { ActionType: ActionType.HttpPolling, Polling: { } polling }
                => (polling.Initial is null ? string.Empty : "A requisição inicial será enviada de novo. ") + "As consultas recomeçam do zero, e a etapa pode esperar até o prazo todo outra vez.",
            // Reexecutar a etapa de callback é uma etapa nova: reenvia a requisição e gera outro endereço (RN-H39).
            { ActionType: ActionType.HttpCallback }
                => "A requisição será enviada de novo, com um novo endereço de callback; o anterior deixa de valer, e a etapa pode esperar até o prazo todo outra vez.",
            _ => null
        };

    /// <summary>O que as passagens reaproveitadas fizeram fora do Noctua: PR, branch, arquivos e links (RN-E14).</summary>
    private static List<ResumeEffectResponse> Effects(IReadOnlyList<ReusedStepRun> reused, Func<string, string> nameOf)
    {
        var effects = new List<ResumeEffectResponse>();
        foreach (var stepRun in reused.Select(r => r.Source).DistinctBy(s => (s.StepKey, s.ItemIndex)))
        {
            if (stepRun.Details?.Artifacts is not { } artifacts)
                continue;

            var name = nameOf(stepRun.StepKey);
            if (artifacts.PullRequestUrl is { } pullRequest)
                effects.Add(new ResumeEffectResponse(stepRun.StepKey, name, "pull-request", pullRequest));
            if (artifacts.Branch is { } branch)
                effects.Add(new ResumeEffectResponse(stepRun.StepKey, name, "branch", branch));
            effects.AddRange(artifacts.Files.Select(file => new ResumeEffectResponse(stepRun.StepKey, name, "file", file)));
            effects.AddRange(artifacts.Links.Select(link => new ResumeEffectResponse(stepRun.StepKey, name, "link", link)));
        }

        return effects;
    }
}
