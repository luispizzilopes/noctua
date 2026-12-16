using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

public static class GitErrors
{
    public static readonly Error NotInstalled = Error.Validation(
        "Git.NotInstalled",
        "O git não foi encontrado no PATH. Instale o git para usar repositórios como espaço de trabalho.");

    public static Error CommandFailed(string detail) => Error.Validation(
        "Git.CommandFailed", $"Não foi possível ler o repositório git: {detail}");
}
