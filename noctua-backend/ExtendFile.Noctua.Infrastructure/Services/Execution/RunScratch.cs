using ExtendFile.Noctua.Domain.Common;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Settings;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>Pastas por execução dentro de <c>~/.noctua</c>: <c>tmp/&lt;runId&gt;</c>, <c>worktrees/&lt;runId&gt;</c> e <c>artifacts/&lt;runId&gt;</c>.</summary>
public sealed class RunScratch : IRunScratch
{
    private readonly NoctuaPaths _paths;
    private readonly ILoggerManager? _logger;

    public RunScratch(NoctuaPaths paths, ILoggerManager? logger = null)
    {
        _paths = paths;
        _logger = logger;
    }

    // Em uso por outro processo ou sem permissão: a próxima limpeza tenta de novo, sem derrubar o fim da execução.
    private void Remove(string folder)
    {
        if (RobustDirectory.TryDelete(folder) is { } problem)
            _logger?.LogWarn(problem, "Não foi possível remover completamente {Folder}; a próxima limpeza tenta de novo.", folder);
    }

    private string RunFolder(Guid runId) => Path.Combine(_paths.Tmp, runId.ToString("N"));
    private string ArtifactsFolder(Guid runId) => Path.Combine(_paths.Artifacts, runId.ToString("N"));

    public string EnsureWorkFolder(Guid runId)
    {
        var folder = Path.Combine(RunFolder(runId), "work");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private string BranchFile(Guid runId, int? itemIndex, Guid workspaceId)
        => Path.Combine(RunFolder(runId), itemIndex is { } index ? $"branch-{workspaceId:N}-{index + 1}.txt" : $"branch-{workspaceId:N}.txt");

    public string? ReadBranch(Guid runId, int? itemIndex, Guid workspaceId)
    {
        var file = BranchFile(runId, itemIndex, workspaceId);
        return File.Exists(file) ? File.ReadAllText(file).Trim() : null;
    }

    public void WriteBranch(Guid runId, int? itemIndex, Guid workspaceId, string branch)
    {
        Directory.CreateDirectory(RunFolder(runId));
        File.WriteAllText(BranchFile(runId, itemIndex, workspaceId), branch);
    }

    public string WorktreePath(Guid runId, int? itemIndex)
        => Path.Combine(_paths.Worktrees, itemIndex is { } index ? $"{runId:N}-{index + 1}" : runId.ToString("N"));

    public string CopyToArtifacts(Guid runId, string sourceRoot, string relativePath)
    {
        var root = Path.GetFullPath(sourceRoot);
        var source = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!PathComparison.IsInside(root, source) || !File.Exists(source))
            throw new FileNotFoundException("Arquivo fora da pasta de trabalho ou inexistente.", relativePath);

        var relative = Path.GetRelativePath(root, source);
        var destination = Path.Combine(ArtifactsFolder(runId), relative);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, overwrite: true);
        return relative;
    }

    public void PurgeArtifacts(Guid runId) => DeleteFolder(ArtifactsFolder(runId));

    public IReadOnlyList<(Guid RunId, string Path)> ListLeftoverFolders()
    {
        var found = new List<(Guid, string)>();
        foreach (var root in new[] { _paths.Tmp, _paths.Worktrees })
        {
            if (!Directory.Exists(root))
                continue;

            foreach (var folder in Directory.EnumerateDirectories(root))
            {
                // O nome é o id da execução (32 dígitos), com sufixo "-<item>" nas cópias de trabalho de repetição.
                var name = System.IO.Path.GetFileName(folder);
                if (name.Length >= 32 && Guid.TryParseExact(name[..32], "N", out var runId))
                    found.Add((runId, folder));
            }
        }

        return found;
    }

    public void DeleteFolder(string path)
    {
        // Só apaga dentro da pasta de dados do Noctua, nunca um caminho qualquer.
        var full = System.IO.Path.GetFullPath(path);
        var inside = new[] { _paths.Tmp, _paths.Worktrees, _paths.Artifacts }
            .Any(root => PathComparison.IsInside(System.IO.Path.GetFullPath(root), full));
        if (!inside)
            throw new InvalidOperationException("Caminho fora da pasta de dados do Noctua.");

        Remove(full);
    }

    public void Cleanup(Guid runId)
    {
        foreach (var folder in new[] { RunFolder(runId), Path.Combine(_paths.Worktrees, runId.ToString("N")) })
        {
            Remove(folder);
        }
    }
}
