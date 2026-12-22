using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Services;

/// <param name="Definition">A definição da versão registrada na execução, nunca a atual.</param>
/// <param name="Variables">Valores efetivos: os padrões da automação com os da execução por cima.</param>
/// <param name="PreviousOutputs">A última saída de cada etapa já concluída (ou reaproveitada), pela chave da etapa.</param>
public sealed record StepExecutionRequest(
    Guid RunId,
    Guid AutomationId,
    string AutomationName,
    AutomationDocument Definition,
    StepDocument Step,
    int? ItemIndex,
    int Attempt,
    IReadOnlyDictionary<string, string> Variables,
    IReadOnlyDictionary<string, StepOutput> PreviousOutputs,
    bool IsTest,
    string? Item = null,
    Guid StepRunId = default,
    RedoContext? Redo = null,
    PollState? Poll = null,
    CallbackState? Callback = null);

/// <summary>Em refação (RN-S24): a saída que o revisor recusou e o comentário dele, para a nova passagem corrigir.</summary>
public sealed record RedoContext(StepOutput? PreviousOutput, string ReviewerComment);

public enum StepOutcomeKind
{
    Succeeded = 1,
    NothingFound = 2,
    Failed = 3,
    Cancelled = 4,

    /// <summary>Etapa de polling: a consulta não decidiu; a execução espera a próxima (RN-H23).</summary>
    Waiting = 5,

    /// <summary>Etapa de polling: o prazo ou o máximo de consultas venceu com a ação \"expirar\" (RN-H21).</summary>
    Expired = 6,

    /// <summary>Etapa de callback: a requisição inicial foi aceita e a execução espera o serviço chamar de volta (RN-H32).</summary>
    WaitingCallback = 7
}

/// <param name="PartialChanges">O que a etapa já tinha alterado quando foi interrompida (arquivos, branch); vai para o resultado (RN-E04).</param>
/// <param name="Details">Modelo usado, consumo, bloqueios e artefatos; gravados na passagem pela etapa.</param>
public sealed record StepOutcome(
    StepOutcomeKind Kind, StepOutput? Output = null, StepFailure? Failure = null, IReadOnlyList<string>? PartialChanges = null,
    StepRunDetails? Details = null, PollReport? Poll = null, DateTime? NextPollAtUtc = null)
{
    public static StepOutcome Succeeded(StepOutput output, StepRunDetails? details = null) => new(StepOutcomeKind.Succeeded, output, Details: details);
    public static StepOutcome NothingFound(StepOutput output, StepRunDetails? details = null) => new(StepOutcomeKind.NothingFound, output, Details: details);
    public static StepOutcome Failed(StepFailure failure, StepRunDetails? details = null, IReadOnlyList<string>? partialChanges = null)
        => new(StepOutcomeKind.Failed, Failure: failure, PartialChanges: partialChanges, Details: details);
    public static StepOutcome Cancelled(IReadOnlyList<string>? partialChanges = null, StepRunDetails? details = null)
        => new(StepOutcomeKind.Cancelled, PartialChanges: partialChanges, Details: details);

    public StepOutcome WithPoll(PollReport poll) => this with { Poll = poll };

    /// <summary>Callback: a inicial foi aceita; grava e estaciona a execução em Aguardando (\"chamada\"), sem vaga (RN-H32).</summary>
    public static StepOutcome WaitForCallback(StepRunDetails? details = null) => new(StepOutcomeKind.WaitingCallback, Details: details);

    /// <summary>Consulta sem decisão: grava o estado e estaciona a execução até <paramref name="nextPollAtUtc"/>.</summary>
    public static StepOutcome WaitForPoll(PollReport poll, DateTime nextPollAtUtc)
        => new(StepOutcomeKind.Waiting, Poll: poll, NextPollAtUtc: nextPollAtUtc);

    public static StepOutcome ExpiredPoll(StepFailure failure, PollReport poll) => new(StepOutcomeKind.Expired, Failure: failure, Poll: poll);
}
