using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Entities;

/// <summary>
/// Pedido de aprovação manual antes de <see cref="NextStepKey"/> (RN-S08). Guarda de qual passagem vem a saída a aprovar
/// (<see cref="StepRunId"/>), até quando vale e a decisão tomada.
/// </summary>
public class Approval
{
    public Guid Id { get; private set; }
    public Guid StepRunId { get; private set; }
    public string SourceStepKey { get; private set; } = string.Empty;
    public int? ItemIndex { get; private set; }
    public string NextStepKey { get; private set; } = string.Empty;
    public DateTime RequestedAtUtc { get; private set; }
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? WarnedAtUtc { get; private set; }

    /// <summary>Política da ligação copiada na hora do pedido: o job de expiração não recarrega a definição (RN-A09).</summary>
    public ExpiryAction OnExpire { get; private set; } = ExpiryAction.Expire;
    public int MaxExtensions { get; private set; } = ApprovalPolicy.DefaultMaxExtensions;
    public int ExtensionCount { get; private set; }
    public DateTime? DecidedAtUtc { get; private set; }
    public ApprovalDecision Decision { get; private set; }
    public string? Comment { get; private set; }

    /// <summary>Em "refazer": a nova passagem pela etapa já recebeu a saída anterior e o comentário.</summary>
    public bool RedoConsumed { get; private set; }

    private Approval() { }

    internal Approval(Guid stepRunId, string sourceStepKey, int? itemIndex, string nextStepKey, DateTime requestedAtUtc, DateTime expiresAtUtc, ApprovalPolicy? policy = null)
    {
        Id = Guid.NewGuid();
        StepRunId = stepRunId;
        SourceStepKey = sourceStepKey;
        ItemIndex = itemIndex;
        NextStepKey = nextStepKey;
        RequestedAtUtc = requestedAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        Decision = ApprovalDecision.Pending;
        var effective = policy ?? ApprovalPolicy.Default;
        OnExpire = effective.OnExpire;
        MaxExtensions = effective.MaxExtensions;
    }

    public bool IsPending => Decision == ApprovalDecision.Pending;

    internal void Decide(ApprovalDecision decision, string? comment, DateTime nowUtc)
    {
        Decision = decision;
        Comment = comment;
        DecidedAtUtc = nowUtc;
    }

    internal void MarkWarned(DateTime nowUtc) => WarnedAtUtc = nowUtc;

    /// <summary>Empurra o prazo e libera um novo aviso de 1 h para o novo vencimento (RN-S28).</summary>
    internal void Extend(TimeSpan by)
    {
        ExpiresAtUtc += by;
        ExtensionCount++;
        WarnedAtUtc = null;
    }

    internal void ConsumeRedo() => RedoConsumed = true;
}

/// <summary>Um item de uma repetição por item (RN-S17 a RN-S21), com o resultado da última etapa do bloco para ele.</summary>
public class ItemRun
{
    public Guid Id { get; private set; }
    public string RepeatStepKey { get; private set; } = string.Empty;
    public int Index { get; private set; }
    public string Value { get; private set; } = string.Empty;
    public ItemRunState State { get; private set; }
    public string? Summary { get; private set; }
    public string? FieldsJson { get; private set; }
    public string? FailureMessage { get; private set; }

    private ItemRun() { }

    internal ItemRun(string repeatStepKey, int index, string value, ItemRunState state)
    {
        Id = Guid.NewGuid();
        RepeatStepKey = repeatStepKey;
        Index = index;
        Value = value;
        State = state;
    }

    /// <summary>Cópia para a execução retomada: o bloco já terminado antes do ponto de partida aparece igual (RN-E13).</summary>
    internal ItemRun CopyForResume() => new(RepeatStepKey, Index, Value, State)
    {
        Summary = Summary,
        FieldsJson = FieldsJson,
        FailureMessage = FailureMessage
    };

    internal void Start() => State = ItemRunState.Running;

    internal void Succeed(string? summary, string? fieldsJson)
    {
        State = ItemRunState.Succeeded;
        Summary = summary;
        FieldsJson = fieldsJson;
    }

    internal void Fail(string message)
    {
        State = ItemRunState.Failed;
        FailureMessage = message;
    }
}

/// <summary>Versão da saída de uma etapa. A versão 1 é a original; aprovar com edição cria a seguinte em vez de sobrescrever.</summary>
public class StepOutputVersion
{
    public Guid Id { get; private set; }
    public Guid StepRunId { get; private set; }
    public int Version { get; private set; }
    public StepOutput Output { get; private set; } = new(string.Empty);
    public bool Edited { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private StepOutputVersion() { }

    internal StepOutputVersion(Guid stepRunId, int version, StepOutput output, bool edited, DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();
        StepRunId = stepRunId;
        Version = version;
        Output = output;
        Edited = edited;
        CreatedAtUtc = createdAtUtc;
    }
}

/// <summary>
/// Resultado de uma condição de saída avaliada para uma passagem (RN-S05). Persistido: reexecuções e reinícios nunca
/// reavaliam (a pergunta em linguagem natural custa uso e pode variar).
/// </summary>
public class ConditionEvaluation
{
    public Guid Id { get; private set; }
    public Guid StepRunId { get; private set; }

    /// <summary>Posição da saída na lista de ligações da etapa (a ordem de avaliação, RN-S15).</summary>
    public int LinkIndex { get; private set; }
    public ConditionKind Kind { get; private set; }
    public bool Result { get; private set; }
    public string? Reason { get; private set; }
    public DateTime EvaluatedAtUtc { get; private set; }

    private ConditionEvaluation() { }

    internal ConditionEvaluation(Guid stepRunId, int linkIndex, ConditionKind kind, bool result, string? reason, DateTime evaluatedAtUtc)
    {
        Id = Guid.NewGuid();
        StepRunId = stepRunId;
        LinkIndex = linkIndex;
        Kind = kind;
        Result = result;
        Reason = reason;
        EvaluatedAtUtc = evaluatedAtUtc;
    }
}

/// <summary>Resultado de uma avaliação de condição, ainda sem vínculo com a execução.</summary>
public sealed record EvaluationRecord(int LinkIndex, ConditionKind Kind, bool Result, string? Reason);
