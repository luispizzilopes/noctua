using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Entities;

/// <summary>
/// Uma passagem por uma etapa (ou por um item de repetição) dentro de uma execução. Cada nova tentativa é outro
/// <see cref="StepRun"/> com <see cref="Attempt"/> maior; as saídas reaproveitadas de uma reexecução vêm como Reused.
/// </summary>
public class StepRun
{
    public Guid Id { get; private set; }
    public Guid StepId { get; private set; }
    public string StepKey { get; private set; } = string.Empty;
    public int? ItemIndex { get; private set; }
    public int Attempt { get; private set; }

    /// <summary>Quantas vezes a etapa já foi refeita por rejeição quando esta passagem começou (RN-S24); a contagem de tentativas recomeça a cada refação.</summary>
    public int Revision { get; private set; }
    public StepRunState State { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? FinishedAtUtc { get; private set; }
    public StepOutput? Output { get; private set; }
    public StepFailure? Failure { get; private set; }
    public StepRunDetails? Details { get; private set; }

    /// <summary>Numa passagem reaproveitada, a execução de onde a saída veio (RN-E13).</summary>
    public Guid? ReusedFromRunId { get; private set; }

    /// <summary>Só nas etapas de polling: o estado da espera, que vive entre as passagens pela fila (RN-H23).</summary>
    public PollState? Poll { get; private set; }

    private StepRun() { }

    internal StepRun(Guid stepId, string stepKey, int? itemIndex, int attempt, DateTime startedAtUtc, int revision = 0)
    {
        Revision = revision;
        Id = Guid.NewGuid();
        StepId = stepId;
        StepKey = stepKey;
        ItemIndex = itemIndex;
        Attempt = attempt;
        State = StepRunState.Running;
        StartedAtUtc = startedAtUtc;
    }

    /// <summary>
    /// Cópia da passagem de outra execução: sem chamar o Claude e sem consumo, então o uso da etapa original não vem junto
    /// (RN-E13). <paramref name="output"/> é a saída que valeu para as etapas seguintes, já com a edição da aprovação.
    /// </summary>
    internal static StepRun Reuse(StepRun source, Guid sourceRunId, StepOutput? output, DateTime nowUtc) => new()
    {
        Id = Guid.NewGuid(),
        StepId = source.StepId,
        StepKey = source.StepKey,
        ItemIndex = source.ItemIndex,
        Attempt = source.Attempt,
        Revision = source.Revision,
        State = StepRunState.Reused,
        StartedAtUtc = nowUtc,
        FinishedAtUtc = nowUtc,
        Output = output,
        Details = source.Details is null ? null : source.Details with { Usage = null },
        ReusedFromRunId = sourceRunId
    };

    public bool IsOpen => State == StepRunState.Running;

    internal void SetPoll(PollState? poll) => Poll = poll;

    internal void Finish(StepRunState state, StepOutput? output, StepFailure? failure, DateTime nowUtc, StepRunDetails? details = null)
    {
        Details = details ?? Details;
        State = state;
        Output = output;
        Failure = failure;
        FinishedAtUtc = nowUtc;
    }
}
