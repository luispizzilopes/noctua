using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Aggregates;

/// <summary>
/// Automação (RN-A01): um conjunto nomeado de etapas em cascata, com gatilhos e destino. Agregado único: a definição
/// é pequena (no máximo <see cref="Defaults.MaxSteps"/> etapas) e toda regra de grafo precisa da visão completa.
/// Toda alteração atualiza <see cref="UpdatedAtUtc"/>, o que faz duas edições simultâneas colidirem na versão.
/// A definição entra e sai por <see cref="AutomationDocument"/>; as versões (RN-A08) são <see cref="AutomationVersion"/>.
/// </summary>
public partial class Automation : AggregateRoot<Guid>
{
    private readonly List<Step> _steps = [];
    private readonly List<StepLink> _links = [];
    private readonly List<Trigger> _triggers = [];
    private readonly List<AutomationTag> _tags = [];
    private readonly List<EntryColumn> _entryColumns = [];
    private readonly List<AutomationPendency> _pendencies = [];

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public AutomationStatus Status { get; private set; } = AutomationStatus.Draft;
    public IReadOnlyList<Variable> Variables { get; private set; } = [];
    public Guid? ModelProfileId { get; private set; }
    public DestinationKind? DestinationKind { get; private set; }
    public Guid? DestinationId { get; private set; }

    /// <summary>Pasta de organização (RN-A17); nulo = raiz. Não faz parte da definição versionada.</summary>
    public Guid? FolderId { get; private set; }

    public TaskCreationMode TaskCreationMode { get; private set; } = Defaults.DefaultTaskCreationMode;
    public MissedRunPolicy MissedRunPolicy { get; private set; } = Defaults.DefaultMissedRunPolicy;
    public OverlapPolicy OverlapPolicy { get; private set; } = Defaults.DefaultOverlapPolicy;
    public AutomationPriority Priority { get; private set; } = Defaults.DefaultPriority;

    /// <summary>Nulo: o padrão da instância (RN-S09).</summary>
    public int? ApprovalDeadlineHours { get; private set; }
    public int? MaxRunsPerDay { get; private set; }
    public decimal? MaxCostPerMonth { get; private set; }
    public bool CreateTaskWhenNoAction { get; private set; }

    /// <summary>Dia (<c>yyyyMMdd</c>) e mês (<c>yyyyMM</c>) em que o aviso de orçamento atingido já foi emitido: um aviso por período (RN-L05).</summary>
    public string? BudgetNotifiedDay { get; private set; }
    public string? BudgetNotifiedMonth { get; private set; }

    /// <summary>Modo "uma por item encontrado" sem repetição: a etapa e o campo de lista de onde saem os itens.</summary>
    public string? ItemSourceStepKey { get; private set; }
    public string? ItemSourceField { get; private set; }

    /// <summary>Número da versão mais recente (0 enquanto nunca foi ativada).</summary>
    public int CurrentVersion { get; private set; }

    /// <summary>Já foi ativada alguma vez: a partir daí cada alteração salva gera uma versão (RN-A08).</summary>
    public bool EverActivated { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    /// <summary>Exclusão lógica (RN-A11, "manter histórico"): some das listagens, o histórico continua consultável.</summary>
    public DateTime? DeletedAtUtc { get; private set; }

    public IReadOnlyList<Step> Steps => _steps;
    public IReadOnlyList<StepLink> Links => _links;
    public IReadOnlyList<Trigger> Triggers => _triggers;
    public IReadOnlyList<AutomationTag> Tags => _tags;
    public IReadOnlyList<EntryColumn> EntryColumns => _entryColumns;

    /// <summary>O que a importação deixou para quem importou resolver; bloqueia a ativação enquanto houver (RN-A14).</summary>
    public IReadOnlyList<AutomationPendency> Pendencies => _pendencies;

    public DestinationRef? Destination
        => DestinationKind is { } kind && DestinationId is { } id ? new DestinationRef(kind, id) : null;

    public bool IsDeleted => DeletedAtUtc is not null;
    public bool HasUnrestrictedStep => _steps.Any(s => s.Unrestricted);

    private Automation() { }

    // ---------- estados

    public ErrorOr<Success> Pause(DateTime nowUtc) => Transition(Status == AutomationStatus.Active, AutomationStatus.Paused, nowUtc);

    /// <summary>Pausa automática por falhas seguidas (RN-E07), feita pelo motor.</summary>
    public ErrorOr<Success> Suspend(DateTime nowUtc) => Transition(Status == AutomationStatus.Active, AutomationStatus.Suspended, nowUtc);

    /// <summary>Suspensão por falhas seguidas (RN-E07): igual a <see cref="Suspend"/>, e avisa quem notifica.</summary>
    public ErrorOr<Success> SuspendForFailures(int failures, DateTime nowUtc)
    {
        var result = Suspend(nowUtc);
        if (!result.IsError)
            AddEvent(new AutomationFailureThresholdReached(Id, failures));
        return result;
    }

    public ErrorOr<Success> Archive(DateTime nowUtc)
        => Transition(Status != AutomationStatus.Archived && !IsDeleted, AutomationStatus.Archived, nowUtc);

    /// <summary>Restaura uma automação arquivada para Rascunho: precisa ser validada e ativada de novo.</summary>
    public ErrorOr<Success> Unarchive(DateTime nowUtc) => Transition(Status == AutomationStatus.Archived, AutomationStatus.Draft, nowUtc);

    /// <summary>
    /// Volta a Rascunho depois de uma importação que substituiu a definição: o conteúdo importado só roda depois de
    /// revisado e ativado de novo (RN-A14). Exclui automações arquivadas, que precisam ser restauradas antes.
    /// </summary>
    public ErrorOr<Success> ReturnToDraft(DateTime nowUtc)
        => Transition(Status != AutomationStatus.Archived && !IsDeleted, AutomationStatus.Draft, nowUtc);

    public void MarkDeleted(DateTime nowUtc)
    {
        DeletedAtUtc = nowUtc;
        UpdatedAtUtc = nowUtc;
    }

    private ErrorOr<Success> Transition(bool allowed, AutomationStatus target, DateTime nowUtc)
    {
        if (!allowed)
            return AutomationErrors.InvalidTransition;

        Status = target;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    // ---------- versões

    /// <summary>Registra a próxima versão com o snapshot informado (RN-A08).</summary>
    public AutomationVersion RecordVersion(string snapshotJson, DateTime nowUtc)
    {
        CurrentVersion++;
        UpdatedAtUtc = nowUtc;
        return new AutomationVersion(Id, CurrentVersion, snapshotJson, nowUtc);
    }

    // ---------- definição como documento

    /// <summary>A definição atual, com todos os padrões resolvidos e as identidades estáveis, na ordem do usuário.</summary>
    public AutomationDocument ToDocument()
    {
        var keyById = _steps.ToDictionary(s => s.Id, s => s.Key);

        var steps = _steps.OrderBy(s => s.Position).Select(step => new StepDocument(
            Key: step.Key,
            Name: step.Name,
            Instruction: step.Instruction,
            ActionType: step.ActionType,
            Id: step.Id,
            ModelProfileId: step.ModelProfileId,
            WorkspaceId: step.WorkspaceId,
            Permissions: step.Permissions,
            MaxDurationMinutes: step.MaxDurationMinutes,
            MaxRetries: step.MaxRetries,
            ReturnFields: step.ReturnFields,
            ContextFiles: step.ContextFiles,
            DestinationOverride: step.DestinationOverride,
            Optional: step.Optional,
            Repeat: step.Repeat,
            Unrestricted: step.Unrestricted,
            UnrestrictedConfirmation: null,
            Links: _links.Where(l => l.FromStepId == step.Id).OrderBy(l => l.Order)
                .Select(l => new LinkDocument(keyById[l.ToStepId], l.Condition, l.Timing, l.RequiresApproval,
                    l.ApprovalPolicy.IsDefault ? null : l.ApprovalPolicy)).ToList(),
            Email: step.Email,
            Http: step.Http,
            Polling: step.Polling,
            Callback: step.Callback)).ToList();

        var triggers = _triggers.OrderBy(t => t.Position).Select(t =>
            new TriggerDocument(t.Schedule, t.Id, t.StartsAtUtc, t.EndsAtUtc, t.MaxRuns, t.TimeZoneId)).ToList();

        var settings = new SettingsDocument(
            TaskCreationMode, _entryColumns.OrderBy(e => e.State).Select(e => new EntryColumnDocument(e.State, e.ColumnId)).ToList(),
            MissedRunPolicy, OverlapPolicy, Priority, ApprovalDeadlineHours, MaxRunsPerDay, MaxCostPerMonth, CreateTaskWhenNoAction,
            ItemSourceStepKey is { } itemStep && ItemSourceField is { } itemField ? new ItemSourceDocument(itemStep, itemField) : null);

        return new AutomationDocument(
            Name, Description,
            _tags.Select(t => t.Value).Order(StringComparer.OrdinalIgnoreCase).ToList(),
            Variables.Select(v => new VariableDocument(v.Name, v.DefaultValue, v.Description)).ToList(),
            ModelProfileId, Destination, settings, steps, triggers);
    }

    /// <summary>
    /// Renomeia a chave de uma etapa mantendo a identidade e atualizando as referências <c>{etapas.&lt;chave&gt;...}</c>
    /// nas instruções e nas repetições das demais etapas.
    /// </summary>
    public ErrorOr<Success> RenameStepKey(Guid stepId, string newKey, DateTime nowUtc)
    {
        var step = _steps.FirstOrDefault(s => s.Id == stepId);
        if (step is null)
            return AutomationErrors.Invalid("steps", "Etapa não encontrada.");
        if (IsArchivedOrDeleted())
            return AutomationErrors.Archived;

        var key = newKey?.Trim() ?? string.Empty;
        if (!Variable.IsValidName(key) || key.Length > Defaults.StepKeyMaxLength)
            return AutomationErrors.Invalid("steps.key", "A chave deve começar com letra minúscula e ter só letras minúsculas, números e _.");
        if (_steps.Any(s => s.Id != stepId && s.Key == key))
            return AutomationErrors.Invalid("steps.key", $"Já existe uma etapa com a chave \"{key}\".");

        var renames = new Dictionary<string, string> { [step.Key] = key };
        foreach (var other in _steps)
        {
            var repeat = other.Repeat is null ? null : other.Repeat with
            {
                SourceStepKey = Rename(other.Repeat.SourceStepKey, renames),
                EndStepKey = other.Repeat.EndStepKey is null ? null : Rename(other.Repeat.EndStepKey, renames)
            };
            other.Rekey(other.Id == stepId ? key : other.Key, Instruction.RewriteStepKeys(other.Instruction, renames), repeat);
        }

        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }

    private bool IsArchivedOrDeleted() => Status == AutomationStatus.Archived || IsDeleted;

    private static string Rename(string key, IReadOnlyDictionary<string, string> renames)
        => renames.TryGetValue(key, out var renamed) ? renamed : key;
}
