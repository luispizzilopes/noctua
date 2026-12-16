using System.Text.Json;
using System.Text.Json.Nodes;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Execution.Pipeline;

/// <summary>
/// Executa uma etapa como cadeia de passos (resolver modelo, preparar espaço, renderizar instrução, resolver permissões,
/// invocar o Claude, validar retorno, recolher artefatos). O primeiro passo que devolve um resultado encerra a cadeia.
/// Falhas viram <see cref="StepOutcome"/>; o cancelamento volta como Cancelada com o que já havia sido alterado (RN-E04).
/// </summary>
public sealed class StepExecutionPipeline : IStepExecutor
{
    private readonly IReadOnlyList<IStepPipelineStep> _steps;
    private readonly ISecretMaskerFactory _maskers;
    private readonly IRunLogStore _logStore;
    private readonly IRealtimeNotifier _realtime;
    private readonly IClock _clock;
    private readonly IInstanceTimeZoneProvider _timeZones;

    public StepExecutionPipeline(
        IEnumerable<IStepPipelineStep> steps, ISecretMaskerFactory maskers, IRunLogStore logStore, IRealtimeNotifier realtime,
        IClock clock, IInstanceTimeZoneProvider timeZones)
    {
        _steps = steps.ToList();
        _maskers = maskers;
        _logStore = logStore;
        _realtime = realtime;
        _clock = clock;
        _timeZones = timeZones;
    }

    public async Task<StepOutcome> ExecuteAsync(StepExecutionRequest request, CancellationToken cancellationToken)
    {
        var masker = await _maskers.CreateAsync(CancellationToken.None);
        var zone = await ZoneOfAsync(request);

        await using var log = new RunLogSession(
            request.RunId, request.StepRunId, request.Attempt, masker, _logStore, _realtime, _clock);
        var context = new StepExecutionContext(request, masker, log, TimeZoneInfo.ConvertTimeFromUtc(_clock.UtcNow, zone));

        log.Add("step-started", new { step = request.Step.Key, attempt = request.Attempt, item = request.ItemIndex });

        try
        {
            foreach (var step in _steps)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var outcome = await step.ExecuteAsync(context, cancellationToken);
                if (outcome is not null)
                    return await FinishAsync(context, outcome);
            }

            return await FinishAsync(context, BuildSuccess(context));
        }
        catch (OperationCanceledException)
        {
            return await FinishAsync(context, StepOutcome.Cancelled(context.PartialChanges(), context.BuildDetails()));
        }
        finally
        {
            // Dê certo ou não: a cópia de trabalho isolada some e o que ficou sem commit vai para a branch.
            await context.RunCleanupsAsync();
        }
    }

    private async Task<StepOutcome> FinishAsync(StepExecutionContext context, StepOutcome outcome)
    {
        context.Log.Add("step-finished", new { kind = outcome.Kind.ToString(), failure = outcome.Failure?.Message });
        await context.Log.FlushAsync();
        return outcome;
    }

    private static StepOutcome BuildSuccess(StepExecutionContext context)
    {
        var result = context.Result!;
        var fields = new JsonObject();
        foreach (var (name, value) in result.Fields)
            fields[name] = value?.DeepClone();

        // O retorno padrão mora junto dos campos: assim {etapas.x.conteudo} e {etapas.x.artefatos} funcionam como os demais.
        fields["conteudo"] = result.Content;
        fields["artefatos"] = JsonSerializer.SerializeToNode(new
        {
            arquivos = context.Artifacts.Files,
            links = context.Artifacts.Links,
            branch = context.Artifacts.Branch,
            pr = context.Artifacts.PullRequestUrl
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        var output = new StepOutput(result.Summary, fields.ToJsonString());
        var details = context.BuildDetails();
        return result.NothingFound ? StepOutcome.NothingFound(output, details) : StepOutcome.Succeeded(output, details);
    }

    /// <summary>O fuso do primeiro gatilho que define um; sem ele, o da instância (RN-G01).</summary>
    private async Task<TimeZoneInfo> ZoneOfAsync(StepExecutionRequest request)
    {
        var id = request.Definition.Triggers?.Select(t => t.TimeZoneId).FirstOrDefault(z => !string.IsNullOrWhiteSpace(z));
        if (id is not null)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                // Cai para o fuso da instância.
            }
        }

        return await _timeZones.GetAsync();
    }
}
