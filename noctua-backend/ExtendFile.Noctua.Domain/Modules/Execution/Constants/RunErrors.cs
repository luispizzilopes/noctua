using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Execution.Constants;

public static class RunErrors
{
    public static readonly Error NotFound = Error.NotFound("Run.NotFound", "Execução não encontrada.");

    public static readonly Error AlreadyFinal = Error.Conflict(
        "Run.AlreadyFinal", "A execução já terminou e não pode mais ser alterada.");

    public static readonly Error AutomationNotActive = Error.Conflict(
        "Run.AutomationNotActive", "Só é possível executar agora uma automação Ativa.");

    public static readonly Error TestOnlyDraft = Error.Conflict(
        "Run.TestOnlyDraft", "A execução de teste é só para automações em Rascunho.");

    public static readonly Error AutomationUnavailable = Error.Conflict(
        "Run.AutomationUnavailable", "A automação está arquivada ou foi excluída e não pode ser executada.");

    public static readonly Error VersionUnavailable = Error.Failure(
        "Run.VersionUnavailable", "A versão da automação usada por essa execução não está mais disponível.");

    public static readonly Error NotFinal = Error.Conflict(
        "Run.NotFinal", "Só uma execução que já terminou pode ser reexecutada.");

    public static readonly Error NothingToResume = Error.Conflict(
        "Run.NothingToResume", "Essa execução não parou numa etapa: reexecute do início.");

    public static readonly Error NoSteps = Error.Failure(
        "Run.NoSteps", "A definição da automação não tem etapas.");

    public static Error InvalidTransition(RunState from, string action) => Error.Conflict(
        "Run.InvalidTransition", $"Transição inválida: não é possível {action} uma execução no estado {from}.");

    public static Error UnknownVariable(string name) => Error.Validation(
        $"variables.{name}", $"A automação não define a variável \"{name}\".");

    public static Error StepMissing(string key) => Error.Failure(
        "Run.StepMissing", $"A etapa \"{key}\" não existe na versão da automação usada pela execução.");

    public static readonly Error NotAwaitingApproval = Error.Conflict(
        "Run.NotAwaitingApproval", "Essa execução não está aguardando aprovação.");

    public static readonly Error RedoCommentRequired = Error.Validation(
        "comment", "Escreva o que deve mudar: o comentário é obrigatório para pedir que a etapa seja refeita.");

    public static Error RedoLimitReached(int limit) => Error.Conflict(
        "Run.RedoLimitReached", $"A etapa já foi refeita {limit} vez(es), o limite por execução. Aprove ou encerre a execução.");

    public static readonly Error InvalidEditedOutput = Error.Validation(
        "editedOutput", "A saída editada deve ter um resumo de até 280 caracteres e os campos em JSON (objeto).");
}
