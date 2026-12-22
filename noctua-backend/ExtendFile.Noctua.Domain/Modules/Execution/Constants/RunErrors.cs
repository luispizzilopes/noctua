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
        "Run.NotFinal", "Só uma execução que já terminou pode ser reexecutada. Se ela ainda está em andamento, cancele-a primeiro.");

    public static readonly Error NothingToResume = Error.Conflict(
        "Run.NothingToResume", "Essa execução não parou numa etapa: reexecute do início.");

    public static Error StepNotReached(string key) => Error.Validation(
        "fromStepKey", $"A etapa \"{key}\" não faz parte do caminho que essa execução percorreu, então não dá para retomar a partir dela.");

    public static readonly Error NoSteps = Error.Failure(
        "Run.NoSteps", "A definição da automação não tem etapas.");

    public static Error InvalidTransition(RunState from, string action) => Error.Conflict(
        "Run.InvalidTransition", $"Transição inválida: não é possível {action} uma execução no estado {from}.");

    public static Error UnknownVariable(string name) => Error.Validation(
        $"variables.{name}", $"A automação não define a variável \"{name}\".");

    public static Error StepMissing(string key) => Error.Failure(
        "Run.StepMissing", $"A etapa \"{key}\" não existe na versão da automação usada pela execução.");

    public static readonly Error PollInFlight = Error.Conflict(
        "Run.PollInFlight", "Já há uma consulta em andamento para essa espera.");

    public static readonly Error NotWaitingForPoll = Error.Conflict(
        "Run.NotWaitingForPoll", "Essa execução não está esperando a próxima consulta.");

    public static Error PollTooSoon(int seconds) => Error.Conflict(
        "Run.PollTooSoon", $"A última consulta terminou há menos de {seconds} segundos. Espere um pouco para consultar de novo.");

    /// <summary>A resposta única e genérica da rota de callback: nunca diz se o token existe, expirou ou foi consumido (RN-H36).</summary>
    public static readonly Error CallbackRejected = Error.NotFound("Callback.Rejected", "Não encontrado.");

    public static readonly Error NotWaitingForCallback = Error.Conflict(
        "Run.NotWaitingForCallback", "Essa execução não está esperando um callback.");

    public static Error CallbackExtensionLimitReached(int limit) => Error.Conflict(
        "Run.CallbackExtensionLimitReached", $"A espera já foi prorrogada {limit} vez(es), o limite da etapa.");

    public static readonly Error InvalidCallbackExtension = Error.Validation(
        "extension", "Informe uma prorrogação de 1 minuto a 30 dias.");

    public static readonly Error NotAwaitingApproval = Error.Conflict(
        "Run.NotAwaitingApproval", "Essa execução não está aguardando aprovação.");

    public static Error ApprovalExtensionLimitReached(int limit) => Error.Conflict(
        "Run.ApprovalExtensionLimitReached", $"O prazo dessa aprovação já foi prorrogado {limit} vez(es), o limite. Aprove ou rejeite.");

    public static readonly Error InvalidApprovalExtension = Error.Validation(
        "extension", "Informe uma prorrogação de 1 minuto a 30 dias.");

    public static readonly Error RedoCommentRequired = Error.Validation(
        "comment", "Escreva o que deve mudar: o comentário é obrigatório para pedir que a etapa seja refeita.");

    public static Error RedoLimitReached(int limit) => Error.Conflict(
        "Run.RedoLimitReached", $"A etapa já foi refeita {limit} vez(es), o limite por execução. Aprove ou encerre a execução.");

    public static readonly Error InvalidEditedOutput = Error.Validation(
        "editedOutput", "A saída editada deve ter um resumo de até 280 caracteres e os campos em JSON (objeto).");

    public static readonly Error ResultNotReady = Error.Conflict(
        "Run.ResultNotReady", "O resultado final só existe quando a execução termina.");

    public static readonly Error TaskNotFound = Error.NotFound("Task.NotFound", "Tarefa não encontrada.");

    public static readonly Error TaskNotFromRun = Error.Conflict(
        "Task.NotFromRun", "Essa tarefa não foi criada por uma execução, então não há execução para abrir, aprovar ou repetir.");

    public static readonly Error TaskKindInvalid = Error.Validation("kind", "O tipo da tarefa deve ser \"card\" ou \"todo-item\".");

    /// <summary>Motivo registrado nas execuções puladas pelo orçamento da automação (RN-L05).</summary>
    public const string BudgetReason = "orçamento atingido";

    /// <summary>410: o log completo foi apagado pela retenção; o resultado e os resumos continuam no histórico (RN-E11).</summary>
    public static readonly Error LogExpired = Error.Custom(410, "Run.LogExpired",
        "O log completo dessa execução expirou pela retenção e foi apagado. O estado, os resumos e o resultado final continuam disponíveis.");
}
