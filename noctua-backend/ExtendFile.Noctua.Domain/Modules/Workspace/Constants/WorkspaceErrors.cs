using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

public static class WorkspaceErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "Workspace.NotFound", "Espaço de trabalho não encontrado.");

    public static readonly Error NameInUse = Error.Conflict(
        "Workspace.NameInUse", "Já existe um espaço de trabalho com esse nome.");

    public static readonly Error PathInUse = Error.Conflict(
        "Workspace.PathInUse",
        "Essa pasta já está cadastrada como espaço de trabalho. Duas entradas para a mesma pasta burlariam a trava de escrita (RN-L02).");

    public static readonly Error FolderPickerUnavailable = Error.Failure(
        "Workspace.FolderPicker.Unavailable",
        "Não foi possível abrir o seletor de pastas neste sistema. Digite o caminho da pasta.");

    public static readonly Error NameInvalid = Error.Validation(
        "Workspace.Name",
        $"O nome é obrigatório e deve ter no máximo {Aggregates.Workspace.NameMaxLength} caracteres.");

    public static readonly Error DescriptionInvalid = Error.Validation(
        "Workspace.Description",
        $"A descrição deve ter no máximo {Aggregates.Workspace.DescriptionMaxLength} caracteres.");

    public static readonly Error PathNotAbsolute = Error.Validation(
        "Workspace.Path.NotAbsolute",
        "Informe o caminho absoluto da pasta (por exemplo, /Users/voce/projetos/kerdos). Atalhos como ~ não são aceitos.");

    public static readonly Error PathNotDirectory = Error.Validation(
        "Workspace.Path.NotDirectory", "O caminho informado não é uma pasta.");

    public static readonly Error BaseBranchNotApplicable = Error.Validation(
        "Workspace.BaseBranch.NotApplicable",
        "A branch base só se aplica a repositórios git; essa pasta não é um repositório.");

    public static readonly Error BaseBranchRequired = Error.Validation(
        "Workspace.BaseBranch.Required", "Repositórios precisam de uma branch base.");

    public static readonly Error RepositoryWithoutBranches = Error.Validation(
        "Workspace.Repository.NoBranches",
        "O repositório ainda não tem nenhuma branch. Faça o primeiro commit antes de cadastrá-lo.");

    public static readonly Error KindInvalid = Error.Validation(
        "Workspace.Kind", "O tipo do espaço de trabalho é inválido.");

    public static readonly Error PolicyInvalid = Error.Validation(
        "Workspace.LocalChangesPolicy", "A política para alterações locais é inválida.");

    public static Error PathMissing(string path) => Error.Validation(
        "Workspace.Path.NotFound", $"A pasta {path} não existe ou não está acessível.");

    public static Error PathSensitive(string path, string reason) => Error.Validation(
        "Workspace.Path.Sensitive",
        $"A pasta {path} não pode ser usada como espaço de trabalho: {reason}.");

    public static Error BaseBranchNotFound(string branch) => Error.Validation(
        "Workspace.BaseBranch.NotFound", $"A branch base \"{branch}\" não existe no repositório.");

    public static Error InUse(IEnumerable<string> automations) => Error.Conflict(
        "Workspace.InUse",
        $"O espaço de trabalho é usado pelas automações ativas: {string.Join(", ", automations)}.");
}
