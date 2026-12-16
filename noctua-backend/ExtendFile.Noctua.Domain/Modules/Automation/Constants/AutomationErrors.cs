using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Constants;

/// <summary>
/// Erros de negócio da automação. Erros de validação da definição usam o caminho do campo como código
/// (ex.: <c>steps[2].links[0].condition</c>), no formato que o frontend usa.
/// </summary>
public static class AutomationErrors
{
    public static readonly Error NotFound = Error.NotFound("Automation.NotFound", "Automação não encontrada.");

    public static readonly Error NameInUse = Error.Conflict(
        "Automation.NameInUse", "Já existe uma automação com esse nome.");

    public static readonly Error Archived = Error.Conflict(
        "Automation.Archived", "A automação está arquivada. Restaure-a para Rascunho antes de editar.");

    public static readonly Error InvalidTransition = Error.Conflict(
        "Automation.InvalidTransition", "Essa mudança de estado não é permitida no estado atual da automação.");

    public static readonly Error PendencyNotFound = Error.NotFound(
        "Automation.Pendency.NotFound", "Pendência não encontrada nessa automação.");

    public static readonly Error VersionNotFound = Error.NotFound(
        "Automation.Version.NotFound", "Versão da automação não encontrada.");

    public static readonly Error TemplateNotFound = Error.NotFound(
        "Automation.Template.NotFound", "Modelo de automação não encontrado.");

    public static readonly Error DeleteNotConfirmed = Error.Validation(
        "confirm", "Confirme a exclusão da automação.");

    public static readonly Error DeleteHistoryChoiceMissing = Error.Validation(
        "keepHistory", "Informe se o histórico de execuções e as tarefas geradas devem ser mantidos.");

    public static readonly Error SnapshotInvalid = Error.Failure(
        "Automation.Snapshot.Invalid", "A versão guardada não pôde ser lida: formato de snapshot desconhecido.");

    public static Error Invalid(string path, string message) => Error.Validation(path, message);

    /// <summary>Automação que ainda não pode ser ativada: cada motivo vira um item, citando etapa ou campo.</summary>
    public static Error ActivationProblem(string path, string message) => Error.Validation(path, message);

    public static Error ChainCycle(IEnumerable<string> names) => Error.Validation(
        "triggers", $"O gatilho encadeado forma um ciclo entre automações: {string.Join(" → ", names)}.");
}
