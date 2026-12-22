using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Organization.Constants;

/// <summary>Erros de negócio de pastas e etiquetas (RN-A17 a RN-A22).</summary>
public static class OrganizationErrors
{
    public static readonly Error FolderNotFound = Error.NotFound("Folder.NotFound", "Pasta não encontrada.");

    public static readonly Error ParentFolderNotFound = Error.NotFound("Folder.Parent.NotFound", "A pasta de destino não existe.");

    public static readonly Error FolderNameInUse = Error.Conflict(
        "Folder.NameInUse", "Já existe uma pasta com esse nome dentro da mesma pasta.");

    public static readonly Error FolderNameInvalid = Error.Validation(
        "Folder.Name",
        $"O nome da pasta é obrigatório, deve ter no máximo {Aggregates.Folder.NameMaxLength} caracteres e não pode ter / nem \\.");

    public static readonly Error FolderDepthExceeded = Error.Validation(
        "Folder.Depth", $"As pastas têm no máximo {Aggregates.Folder.MaxDepth} níveis.");

    public static readonly Error FolderCycle = Error.Conflict(
        "Folder.Cycle", "Uma pasta não pode ser movida para dentro dela mesma nem de uma das suas subpastas.");

    public static readonly Error FolderPathInvalid = Error.Validation(
        "Folder.Path", "O caminho da pasta é inválido.");

    public static readonly Error TagNotFound = Error.NotFound("Tag.NotFound", "Etiqueta não encontrada.");

    public static readonly Error TagNameInvalid = Error.Validation(
        "Tag.Name", $"A etiqueta é obrigatória e deve ter no máximo {ValueObjects.TagName.MaxLength} caracteres.");

    public static readonly Error TagNameInUse = Error.Conflict(
        "Tag.NameInUse", "Já existe uma etiqueta equivalente. Mescle as duas em vez de renomear.");

    public static readonly Error TagColorInvalid = Error.Validation(
        "Tag.Color", "A cor da etiqueta deve estar no formato #RRGGBB.");

    public static readonly Error TagMergeSame = Error.Validation(
        "Tag.Merge", "Escolha duas etiquetas diferentes para mesclar.");

    public static readonly Error TagLimit = Error.Validation(
        "tags", $"Uma automação tem no máximo {Automation.Constants.Defaults.MaxTags} etiquetas.");
}
