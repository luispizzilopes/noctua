using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;
using ExtendFile.Noctua.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Infrastructure.Services.Usage;

/// <summary>
/// Base dos verificadores de uso (RN-K04 e afins): consultam as automações <b>Ativas</b> e não excluídas. Uma
/// automação Pausada ou em Rascunho que aponte para algo removido simplesmente falha na validação de ativação.
/// </summary>
public abstract class AutomationUsageCheckerBase
{
    private readonly AppDbContext _context;

    protected AutomationUsageCheckerBase(AppDbContext context)
    {
        _context = context;
    }

    protected IQueryable<AutomationAggregate> ActiveAutomations
        => _context.Set<AutomationAggregate>().AsNoTracking()
            .Where(a => a.Status == AutomationStatus.Active && a.DeletedAtUtc == null);

    protected static async Task<IReadOnlyList<string>> NamesAsync(IQueryable<string> names, CancellationToken cancellationToken)
        => await names.Distinct().OrderBy(n => n).ToListAsync(cancellationToken);
}

public class WorkspaceUsageChecker : AutomationUsageCheckerBase, IWorkspaceUsageChecker
{
    public WorkspaceUsageChecker(AppDbContext context) : base(context) { }

    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid workspaceId, CancellationToken cancellationToken = default)
        => NamesAsync(ActiveAutomations.Where(a => a.Steps.Any(s => s.WorkspaceId == workspaceId)).Select(a => a.Name), cancellationToken);
}

public class SecretUsageChecker : AutomationUsageCheckerBase, ISecretUsageChecker
{
    public SecretUsageChecker(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(string secretName, CancellationToken cancellationToken = default)
    {
        var placeholder = SecretReferences.Placeholder(secretName);
        var byInstruction = await NamesAsync(ActiveAutomations.Where(a => a.Steps.Any(s => s.Instruction.Contains(placeholder))).Select(a => a.Name), cancellationToken);

        // A requisição HTTP vai em JSON numa coluna só (RN-H04): carrega só as automações que têm etapa HTTP e procura na memória.
        var withHttp = await ActiveAutomations.Where(a => a.Steps.Any(s => s.Http != null || s.Polling != null || s.Callback != null)).ToListAsync(cancellationToken);
        var byHttp = withHttp
            .Where(a => a.Steps.Any(s => (s.Http is { } http && http.Texts().Any(t => t.Contains(placeholder)))
                                         || (s.Polling is { } polling && polling.Texts().Any(t => t.Contains(placeholder)))
                                         || (s.Callback is { } callback && callback.Texts().Any(t => t.Contains(placeholder)))))
            .Select(a => a.Name);

        return byInstruction.Concat(byHttp).Distinct().Order().ToList();
    }
}

public class ModelProfileUsageChecker : AutomationUsageCheckerBase, IModelProfileUsageChecker
{
    public ModelProfileUsageChecker(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<ModelProfileUsage>> GetUsagesAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var automationLevel = await ActiveAutomations.Where(a => a.ModelProfileId == profileId)
            .Select(a => a.Name).ToListAsync(cancellationToken);

        // Projeção com coleção (e não SelectMany): o SQLite não tem APPLY.
        var stepLevel = await ActiveAutomations
            .Where(a => a.Steps.Any(s => s.ModelProfileId == profileId))
            .Select(a => new { Automation = a.Name, Steps = a.Steps.Where(s => s.ModelProfileId == profileId).Select(s => s.Name).ToList() })
            .ToListAsync(cancellationToken);

        return automationLevel.Select(name => new ModelProfileUsage(name))
            .Concat(stepLevel.SelectMany(a => a.Steps.Select(step => new ModelProfileUsage(a.Automation, step))))
            .OrderBy(u => u.AutomationName).ThenBy(u => u.StepName)
            .ToList();
    }
}

public class DestinationUsageChecker : AutomationUsageCheckerBase, IDestinationUsageChecker
{
    public DestinationUsageChecker(AppDbContext context) : base(context) { }

    /// <summary>Destino padrão da automação ou de alguma etapa (RN-K03).</summary>
    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid destinationId, CancellationToken cancellationToken = default)
        => NamesAsync(ActiveAutomations
            .Where(a => a.DestinationId == destinationId || a.Steps.Any(s => s.DestinationId == destinationId))
            .Select(a => a.Name), cancellationToken);
}

public class ColumnUsageChecker : AutomationUsageCheckerBase, IColumnUsageChecker
{
    public ColumnUsageChecker(AppDbContext context) : base(context) { }

    /// <summary>Coluna de entrada por estado do quadro de destino (RN-K08).</summary>
    public Task<IReadOnlyList<string>> GetActiveAutomationNamesAsync(Guid boardId, Guid columnId, CancellationToken cancellationToken = default)
        => NamesAsync(ActiveAutomations
            .Where(a => a.EntryColumns.Any(e => e.ColumnId == columnId))
            .Select(a => a.Name), cancellationToken);
}

/// <summary>
/// Os testes de modelo (<c>POST /instance/claude/test-model</c>) ainda não guardam o resultado, então nenhum modelo
/// consta como reprovado. Quando guardarem, esta classe é trocada por uma que leia o último teste de cada modelo.
/// </summary>
public class NullModelTestHistory : IModelTestHistory
{
    public Task<IReadOnlySet<string>> GetFailedModelsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());
}
