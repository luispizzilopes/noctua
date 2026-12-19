using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using ExtendFile.Noctua.Infrastructure.Services.Execution;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Infrastructure.Services.Git;

public sealed record GitResult(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Succeeded => ExitCode == 0;
    public string Detail => FirstLine(StandardError.Length > 0 ? StandardError : StandardOutput);

    private static string FirstLine(string text)
        => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault()
           ?? "o comando foi recusado.";
}

/// <summary>Roda um programa de linha de comando (<c>git</c>, <c>gh</c>) sem shell e sem prompts, com tempo limite.</summary>
public static class GitProcess
{
    public static async Task<ErrorOr<GitResult>> RunAsync(
        string binary,
        string workingDirectory,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var command = ExecutableLocator.Prepare(binary, WithPlatformOptions(binary, arguments));
        var info = new ProcessStartInfo(command.FileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in command.Arguments)
            info.ArgumentList.Add(argument);

        info.Environment["GIT_TERMINAL_PROMPT"] = "0";   // nunca esperar senha
        info.Environment["GIT_OPTIONAL_LOCKS"] = "0";    // leitura não pode brigar com o git do usuário
        info.Environment["LC_ALL"] = "C";
        foreach (var (key, value) in environment ?? new Dictionary<string, string>())
            info.Environment[key] = value;

        Process? process;
        try
        {
            process = Process.Start(info);
        }
        catch (Win32Exception)
        {
            return GitErrors.NotInstalled;
        }

        if (process is null)
            return GitErrors.NotInstalled;

        using (process)
        {
            process.StandardInput.Close();

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(timeout);

            var standardOutput = process.StandardOutput.ReadToEndAsync(limit.Token);
            var standardError = process.StandardError.ReadToEndAsync(limit.Token);

            try
            {
                await process.WaitForExitAsync(limit.Token);
                return new GitResult(process.ExitCode, (await standardOutput).Trim(), (await standardError).Trim());
            }
            catch (OperationCanceledException)
            {
                Kill(process);
                if (cancellationToken.IsCancellationRequested)
                    throw;

                return GitErrors.CommandFailed("o comando demorou demais para responder.");
            }
        }
    }

    /// <summary>
    /// No Windows o git só abre caminhos acima de 260 caracteres com <c>core.longpaths</c> (worktrees com <c>node_modules</c>
    /// passam disso). Vale só para o próprio git; o <c>gh</c> usa a mesma execução e não recebe a opção.
    /// </summary>
    internal static IReadOnlyList<string> WithPlatformOptions(string binary, IEnumerable<string> arguments, bool? isWindows = null)
    {
        var args = arguments.ToList();
        // Aceita "\" também fora do Windows: o caminho configurado pode ter sido escrito para outro sistema.
        var isGit = Path.GetFileNameWithoutExtension(binary.Replace('\\', '/')).Equals("git", StringComparison.OrdinalIgnoreCase);
        return isGit && (isWindows ?? OperatingSystem.IsWindows()) ? ["-c", "core.longpaths=true", .. args] : args;
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Já terminou.
        }
    }
}
