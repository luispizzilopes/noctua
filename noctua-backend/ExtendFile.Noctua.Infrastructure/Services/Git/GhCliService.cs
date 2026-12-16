using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Git;

/// <summary>Abre o PR com o <c>gh</c> instalado e autenticado pelo usuário. Nunca faz merge (RN-P08).</summary>
public class GhCliService : IPullRequestService
{
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    private readonly string _ghBinary;

    public GhCliService(string ghBinary = "gh")
    {
        _ghBinary = ghBinary;
    }

    public async Task<ErrorOr<string>> CreateAsync(
        string repositoryPath, string baseBranch, string branch, string title, string body, CancellationToken cancellationToken = default)
    {
        if (string.Equals(baseBranch, branch, StringComparison.Ordinal))
            return Error.Validation("Gh.SameBranch", "O PR não pode sair da própria branch base.");

        var created = await GitProcess.RunAsync(
            _ghBinary, repositoryPath,
            ["pr", "create", "--base", baseBranch, "--head", branch, "--title", title, "--body", body],
            Timeout, cancellationToken);

        if (created.IsError)
            return Error.Failure("Gh.NotAvailable", "Não foi possível executar o gh (GitHub CLI). Instale e entre com `gh auth login`.");

        if (!created.Value.Succeeded)
            return Error.Failure("Gh.CreateFailed", $"O gh não conseguiu abrir o PR: {created.Value.Detail}");

        var url = created.Value.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .LastOrDefault(line => line.StartsWith("http", StringComparison.OrdinalIgnoreCase));

        if (url is null)
            return Error.Failure("Gh.NoUrl", "O gh abriu o PR, mas não informou o link.");

        return url;
    }
}
