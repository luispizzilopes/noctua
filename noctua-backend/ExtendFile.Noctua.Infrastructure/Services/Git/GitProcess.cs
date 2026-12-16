using System.ComponentModel;
using System.Diagnostics;
using System.Text;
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
        var info = new ProcessStartInfo(binary)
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
        foreach (var argument in arguments)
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
