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
    bool IsTest);

public enum StepOutcomeKind
{
    Succeeded = 1,
    NothingFound = 2,
    Failed = 3,
    Cancelled = 4
}

/// <param name="PartialChanges">O que a etapa já tinha alterado quando foi interrompida (arquivos, branch); vai para o resultado (RN-E04).</param>
public sealed record StepOutcome(
    StepOutcomeKind Kind, StepOutput? Output = null, StepFailure? Failure = null, IReadOnlyList<string>? PartialChanges = null)
{
    public static StepOutcome Succeeded(StepOutput output) => new(StepOutcomeKind.Succeeded, output);
    public static StepOutcome NothingFound(StepOutput output) => new(StepOutcomeKind.NothingFound, output);
    public static StepOutcome Failed(StepFailure failure) => new(StepOutcomeKind.Failed, Failure: failure);
    public static StepOutcome Cancelled(IReadOnlyList<string>? partialChanges = null) => new(StepOutcomeKind.Cancelled, PartialChanges: partialChanges);
}
