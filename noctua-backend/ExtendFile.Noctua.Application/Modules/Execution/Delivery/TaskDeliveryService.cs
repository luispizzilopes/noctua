using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.Services;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Execution.Delivery;

/// <summary>
/// Entrega o resultado de uma execução como tarefas (RN-E02, RN-E03, RN-K03 a RN-K11). A estratégia do modo da automação decide
/// quais tarefas existem agora; este serviço as grava no destino de forma <b>idempotente</b>: cada tarefa tem uma chave
/// dentro da execução e, achando o vínculo, atualiza em vez de criar. Reprocessar o mesmo evento, ou o mesmo período, é seguro.
/// Roda fora da transação do avanço da execução: falha de entrega vira aviso no resultado, nunca muda o estado dela.
/// </summary>
public class TaskDeliveryService
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly RunDefinitionLoader _loader;
    private readonly IReadOnlyDictionary<TaskCreationMode, ITaskCreationStrategy> _strategies;
    private readonly IReadOnlyDictionary<DestinationKind, ITaskDestination> _destinations;

    public TaskDeliveryService(
        IUnitOfWork unitOfWork, IClock clock, RunDefinitionLoader loader,
        IEnumerable<ITaskCreationStrategy> strategies, IEnumerable<ITaskDestination> destinations)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _loader = loader;
        _strategies = strategies.ToDictionary(s => s.Mode);
        _destinations = destinations.ToDictionary(d => d.Kind);
    }

    public async Task SyncAsync(Guid runId, DeliveryTrigger trigger, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return;

        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(run.AutomationId, cancellationToken);
        if (automation is null)
            return;   // excluída: o histórico segue sem tarefas novas

        var definition = await _loader.LoadAsync(run, cancellationToken);
        if (definition.IsError)
            return;

        var now = _clock.UtcNow;
        var snapshot = RunResultAssembler.Assemble(run, now);
        var plan = _strategies[automation.TaskCreationMode].Plan(new DeliveryInput(run, automation, definition.Value, snapshot, trigger, now));

        foreach (var key in plan.Removals)
            await RemoveAsync(run, key, cancellationToken);

        foreach (var intent in plan.Intents)
            await ApplyAsync(run, automation, intent, now, cancellationToken);

        // O resultado final é montado por último, para já levar os avisos de entrega (RN-E02).
        if (run.IsFinal)
            run.SetResult(RunResultAssembler.Assemble(run, now));

        await _unitOfWork.CommitAsync(cancellationToken);
    }

    private async Task ApplyAsync(Run run, AutomationAggregate automation, TaskIntent intent, DateTime now, CancellationToken cancellationToken)
    {
        var destination = _destinations[intent.Destination.Kind];
        if (!await destination.ExistsAsync(intent.Destination.Id, cancellationToken))
        {
            run.AddDeliveryWarning($"O destino da tarefa \"{intent.Title}\" não existe mais; ela não foi entregue.");
            return;
        }

        var link = await _unitOfWork.RunTaskLinkRepository.FindAsync(run.Id, intent.LinkKey, cancellationToken);
        if (link is not null)
        {
            // O usuário apagou a tarefa: a entrega não a recria a cada passo.
            var current = await destination.LoadAsync(new TaskRef(link.TaskKind, link.TaskId, link.ContainerId), cancellationToken);
            if (current is null)
                return;

            var updated = Build(intent, run, automation, now, current.Content, merge: false);
            if (updated is null)
                return;

            await destination.UpdateAsync(current.Ref, updated, KeyOf(updated), automation, now, cancellationToken);
            return;
        }

        var created = Build(intent, run, automation, now, existing: null, merge: false);
        if (created is null)
            return;

        // Antes de criar, procura a mesma tarefa ainda aberta da automação (RN-K10); aprovações nunca se juntam.
        var dedupKey = KeyOf(created);
        var existing = intent.LinkKey.StartsWith("approval:", StringComparison.Ordinal)
            ? null
            : await destination.FindOpenByDedupKeyAsync(automation.Id, dedupKey, cancellationToken);

        TaskRef target;
        if (existing is not null)
        {
            var merged = Build(intent, run, automation, now, existing.Content, merge: true)!;
            await destination.UpdateAsync(existing.Ref, merged, KeyOf(merged), automation, now, cancellationToken);
            target = existing.Ref;
        }
        else
        {
            target = await destination.CreateAsync(intent.Destination.Id, created, dedupKey, automation, now, cancellationToken);
        }

        await _unitOfWork.RunTaskLinkRepository.AddAsync(
            RunTaskLink.Create(run.Id, automation.Id, intent.LinkKey, target.Kind, target.Id, target.ContainerId, now), cancellationToken);
    }

    private async Task RemoveAsync(Run run, string linkKey, CancellationToken cancellationToken)
    {
        var link = await _unitOfWork.RunTaskLinkRepository.FindAsync(run.Id, linkKey, cancellationToken);
        if (link is null)
            return;

        var destination = _destinations[link.TaskKind == TaskKind.Card ? DestinationKind.Board : DestinationKind.TodoList];
        if (await destination.RemoveIfUntouchedAsync(new TaskRef(link.TaskKind, link.TaskId, link.ContainerId), cancellationToken))
            _unitOfWork.RunTaskLinkRepository.Remove(link);
    }

    private static string KeyOf(TaskContent content) => TaskDedup.KeyFor(content.Title, content.Artifacts);

    /// <param name="existing">O conteúdo atual da tarefa, para preservar o que é dela (recorrências, título).</param>
    /// <param name="merge">Reencontro de uma tarefa aberta de outra execução: mantém o título, soma etiquetas e artefatos e anota a recorrência.</param>
    private static TaskContent? Build(TaskIntent intent, Run run, AutomationAggregate automation, DateTime now, TaskContent? existing, bool merge)
    {
        var labels = automation.Tags.Select(t => t.Value).Concat(run.IsTest ? ["teste"] : []).ToList();
        var date = run.FinishedAtUtc ?? run.StartedAtUtc ?? run.CreatedAtUtc;
        var recurrences = existing?.Recurrences ?? [];
        var title = intent.Title;
        var artifacts = intent.Artifacts;

        // Tarefa que já existe e é equivalente (mesmo título normalizado): mantém a grafia dela, mesmo que a execução traga outra.
        if (existing is not null && TaskDedup.NormalizeTitle(existing.Title) == TaskDedup.NormalizeTitle(intent.Title))
            title = existing.Title;

        if (merge && existing is not null)
        {
            title = existing.Title;
            labels = existing.Labels.Concat(labels).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            artifacts = existing.Artifacts.Concat(intent.Artifacts).DistinctBy(a => (a.Kind, a.Target)).Take(TaskContent.MaxArtifacts).ToList();
            recurrences = [.. recurrences, new TaskRecurrence(now, run.Id)];
        }

        var content = TaskContent.Create(title, intent.Summary, intent.State, labels, date, artifacts, run.Id, automation.Id, recurrences);
        return content.IsError ? null : content.Value;
    }
}
