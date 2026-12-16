using ErrorOr;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <param name="IsRepository">A própria pasta é a raiz de um repositório git (tem <c>.git</c>).</param>
/// <param name="DefaultBranch">Branch padrão: a do <c>origin/HEAD</c> ou, sem remoto, a atual. Pode não existir ainda (repositório sem commits).</param>
/// <param name="Branches">Branches locais e remotas, sem o prefixo do remoto, sem repetição.</param>
public record GitInspection(bool IsRepository, string? DefaultBranch, IReadOnlyList<string> Branches)
{
    public static readonly GitInspection NotRepository = new(false, null, []);
}

public interface IGitService
{
    /// <summary>Lê o estado do repositório. Pasta sem <c>.git</c> volta como "não é repositório", sem rodar o git.</summary>
    Task<ErrorOr<GitInspection>> InspectAsync(string directory, CancellationToken cancellationToken = default);
}
