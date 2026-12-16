using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Infrastructure.Services.Git;

/// <summary>Usa o <c>git</c> instalado na máquina (nunca bibliotecas próprias), sempre sem shell e sem prompts.</summary>
public class GitCliService : IGitService
{
    public static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(20);

    private readonly string _gitBinary;

    public GitCliService(string gitBinary = "git")
    {
        _gitBinary = gitBinary;
    }

    public async Task<ErrorOr<GitInspection>> InspectAsync(string directory, CancellationToken cancellationToken = default)
    {
        // Sem .git não há o que perguntar ao git (e não se gasta um processo com cada pasta comum).
        var dotGit = Path.Combine(directory, ".git");
        if (!Directory.Exists(dotGit) && !File.Exists(dotGit))
            return GitInspection.NotRepository;

        var topLevel = await RunAsync(directory, ["rev-parse", "--show-toplevel"], cancellationToken);
        if (topLevel.IsError)
            return topLevel.Errors;
        if (topLevel.Value.ExitCode != 0)
            return GitErrors.CommandFailed(FirstLine(topLevel.Value.StandardError));

        var refs = await RunAsync(directory,
            ["for-each-ref", "--format=%(refname)", "refs/heads", "refs/remotes"], cancellationToken);
        if (refs.IsError)
            return refs.Errors;
        if (refs.Value.ExitCode != 0)
            return GitErrors.CommandFailed(FirstLine(refs.Value.StandardError));

        var branches = ParseBranches(refs.Value.StandardOutput);
        var defaultBranch = await FindDefaultBranchAsync(directory, cancellationToken);
        if (defaultBranch.IsError)
            return defaultBranch.Errors;

        return new GitInspection(true, defaultBranch.Value, branches);
    }

    /// <summary>A do <c>origin/HEAD</c> (o que o remoto considera padrão) ou, sem remoto, a atual.</summary>
    private async Task<ErrorOr<string?>> FindDefaultBranchAsync(string directory, CancellationToken cancellationToken)
    {
        var remoteHead = await RunAsync(directory, ["symbolic-ref", "--quiet", "--short", "refs/remotes/origin/HEAD"], cancellationToken);
        if (remoteHead.IsError)
            return remoteHead.Errors;
        if (remoteHead.Value.ExitCode == 0 && remoteHead.Value.StandardOutput.Contains('/'))
        {
            var output = remoteHead.Value.StandardOutput;
            return output[(output.IndexOf('/') + 1)..];
        }

        var current = await RunAsync(directory, ["symbolic-ref", "--quiet", "--short", "HEAD"], cancellationToken);
        if (current.IsError)
            return current.Errors;

        // HEAD solto (detached) sai com código 1: sem branch padrão detectável.
        return current.Value.ExitCode == 0 && current.Value.StandardOutput.Length > 0
            ? current.Value.StandardOutput
            : null;
    }

    private static IReadOnlyList<string> ParseBranches(string refNames)
    {
        const string heads = "refs/heads/";
        const string remotes = "refs/remotes/";
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var line in refNames.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith(heads, StringComparison.Ordinal))
            {
                names.Add(line[heads.Length..]);
            }
            else if (line.StartsWith(remotes, StringComparison.Ordinal))
            {
                // refs/remotes/<remoto>/<branch>: descarta o nome do remoto e o ponteiro HEAD.
                var afterRemotes = line[remotes.Length..];
                var slash = afterRemotes.IndexOf('/');
                if (slash < 0)
                    continue;

                var branch = afterRemotes[(slash + 1)..];
                if (branch != "HEAD")
                    names.Add(branch);
            }
        }

        return names.Order(StringComparer.Ordinal).ToList();
    }

    private Task<ErrorOr<GitResult>> RunAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
        => GitProcess.RunAsync(_gitBinary, workingDirectory, arguments, CommandTimeout, cancellationToken);

    private static string FirstLine(string text)
        => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault()
           ?? "o git recusou o comando.";
}
