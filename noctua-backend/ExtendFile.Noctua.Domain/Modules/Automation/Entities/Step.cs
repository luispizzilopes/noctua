using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>Etapa já validada, pronta para virar (ou atualizar) um <see cref="Step"/>.</summary>
public sealed record StepSpec(
    string Key,
    string Name,
    string Instruction,
    ActionType ActionType,
    Guid? ModelProfileId,
    Guid? WorkspaceId,
    PermissionSet Permissions,
    int MaxDurationMinutes,
    int? MaxRetries,
    IReadOnlyList<ReturnField> ReturnFields,
    IReadOnlyList<string> ContextFiles,
    DestinationRef? DestinationOverride,
    bool Optional,
    RepeatSettings? Repeat,
    bool Unrestricted,
    int Position,
    StepEmail? Email = null,
    StepHttp? Http = null,
    StepPolling? Polling = null,
    StepCallback? Callback = null);

/// <summary>
/// Etapa de uma automação (RN-S01). A identidade estável é o <see cref="Id"/>; a <see cref="Key"/> é a chave
/// legível usada em <c>{etapas.&lt;chave&gt;...}</c> e pode ser renomeada sem perder a identidade.
/// </summary>
public class Step
{
    public Guid Id { get; private set; }
    public int Position { get; private set; }
    public string Key { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Instruction { get; private set; } = string.Empty;
    public ActionType ActionType { get; private set; }
    public Guid? ModelProfileId { get; private set; }
    public Guid? WorkspaceId { get; private set; }
    public PermissionSet Permissions { get; private set; } = PermissionSet.Blocked;
    public int MaxDurationMinutes { get; private set; }
    /// <summary>Nulo: o padrão da instância (RN-E06), lido na execução.</summary>
    public int? MaxRetries { get; private set; }
    public IReadOnlyList<ReturnField> ReturnFields { get; private set; } = [];
    public IReadOnlyList<string> ContextFiles { get; private set; } = [];
    public DestinationKind? DestinationKind { get; private set; }
    public Guid? DestinationId { get; private set; }
    public bool Optional { get; private set; }
    public RepeatSettings? Repeat { get; private set; }
    public bool Unrestricted { get; private set; }

    /// <summary>Só nas etapas do tipo E-mail.</summary>
    public StepEmail? Email { get; private set; }

    /// <summary>Só nas etapas do tipo HTTP.</summary>
    public StepHttp? Http { get; private set; }

    /// <summary>Só nas etapas do tipo HTTP com polling.</summary>
    public StepPolling? Polling { get; private set; }

    /// <summary>Só nas etapas do tipo HTTP com callback.</summary>
    public StepCallback? Callback { get; private set; }

    public DestinationRef? DestinationOverride
        => DestinationKind is { } kind && DestinationId is { } id ? new DestinationRef(kind, id) : null;

    private Step() { }

    internal Step(Guid id, StepSpec spec)
    {
        Id = id;
        Apply(spec);
    }

    internal void Apply(StepSpec spec)
    {
        Position = spec.Position;
        Key = spec.Key;
        Name = spec.Name;
        Instruction = spec.Instruction;
        ActionType = spec.ActionType;
        ModelProfileId = spec.ModelProfileId;
        WorkspaceId = spec.WorkspaceId;
        Permissions = spec.Permissions;
        MaxDurationMinutes = spec.MaxDurationMinutes;
        MaxRetries = spec.MaxRetries;
        ReturnFields = spec.ReturnFields;
        ContextFiles = spec.ContextFiles;
        DestinationKind = spec.DestinationOverride?.Kind;
        DestinationId = spec.DestinationOverride?.Id;
        Optional = spec.Optional;
        Repeat = spec.Repeat;
        Unrestricted = spec.Unrestricted;
        Email = spec.Email;
        Http = spec.Http;
        Polling = spec.Polling;
        Callback = spec.Callback;
    }

    internal void AssignWorkspace(Guid workspaceId) => WorkspaceId = workspaceId;

    internal void Rekey(string key, string instruction, RepeatSettings? repeat)
    {
        Key = key;
        Instruction = instruction;
        Repeat = repeat;
    }
}
