namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// Pastas e anotações de uma execução, apagadas quando ela chega a estado final (RN-P03): a pasta de trabalho das etapas
/// sem espaço, a branch da execução e a área de artefatos (que fica).
/// </summary>
public interface IRunScratch
{
    /// <summary>Pasta temporária exclusiva da execução, criada se faltar.</summary>
    string EnsureWorkFolder(Guid runId);

    /// <summary>
    /// A branch já criada para a execução (e o item, em repetição) naquele espaço de trabalho, se houver. A branch é por
    /// repositório: etapas no mesmo repositório acumulam nela, etapas em outro repositório criam a própria.
    /// </summary>
    string? ReadBranch(Guid runId, int? itemIndex, Guid workspaceId);
    void WriteBranch(Guid runId, int? itemIndex, Guid workspaceId, string branch);

    /// <summary>Pasta onde as worktrees da execução ficam (uma por etapa/item).</summary>
    string WorktreePath(Guid runId, int? itemIndex);

    /// <summary>Copia o arquivo para a área de artefatos da execução, mantendo o caminho relativo. Devolve o caminho dentro dela.</summary>
    string CopyToArtifacts(Guid runId, string sourceRoot, string relativePath);

    /// <summary>Apaga os artefatos copiados da execução (retenção, RN-E11).</summary>
    void PurgeArtifacts(Guid runId);

    /// <summary>Pastas em <c>tmp/</c> e <c>worktrees/</c> e a execução a que cada uma pertence (pelo nome), para achar sobras.</summary>
    IReadOnlyList<(Guid RunId, string Path)> ListLeftoverFolders();

    void DeleteFolder(string path);

    /// <summary>Apaga a pasta temporária e as anotações; os artefatos ficam.</summary>
    void Cleanup(Guid runId);
}
