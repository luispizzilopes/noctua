using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Settings;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>Pastas por execução dentro de <c>~/.noctua</c>: <c>tmp/&lt;runId&gt;</c>, <c>worktrees/&lt;runId&gt;</c> e <c>artifacts/&lt;runId&gt;</c>.</summary>
public sealed class RunScratch : IRunScratch
{
    private readonly NoctuaPaths _paths;

    public RunScratch(NoctuaPaths paths)
    {
        _paths = paths;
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
        if (!source.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(source))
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
            .Any(root => full.StartsWith(System.IO.Path.GetFullPath(root) + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal));
        if (!inside)
            throw new InvalidOperationException("Caminho fora da pasta de dados do Noctua.");

        try
        {
            if (Directory.Exists(full))
                Directory.Delete(full, recursive: true);
        }
        catch (IOException)
        {
            // Em uso por outro processo: a próxima limpeza tenta de novo.
        }
    }

    public void Cleanup(Guid runId)
    {
        foreach (var folder in new[] { RunFolder(runId), Path.Combine(_paths.Worktrees, runId.ToString("N")) })
        {
            try
            {
                if (Directory.Exists(folder))
                    Directory.Delete(folder, recursive: true);
            }
            catch (IOException)
            {
                // Em uso por outro processo: sobra para a próxima limpeza, sem derrubar o fim da execução.
            }
        }
    }
}
