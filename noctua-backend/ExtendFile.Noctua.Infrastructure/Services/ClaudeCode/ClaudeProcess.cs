using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using ExtendFile.Noctua.Infrastructure.Services.Execution;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <param name="Started">Falso quando o executável não foi encontrado ou não pôde ser iniciado.</param>
internal sealed record CliResult(bool Started, int ExitCode, string StandardOutput, string StandardError, bool TimedOut)
{
    public static readonly CliResult NotStarted = new(false, -1, string.Empty, string.Empty, false);
}

/// <summary>Detalhes de processo compartilhados pelo runner, pelo probe e pelo teste de modelo.</summary>
internal static class ClaudeProcess
{
    /// <summary>Quanto esperar para o resto da saída chegar depois que o processo termina.</summary>
    public static readonly TimeSpan DrainGrace = TimeSpan.FromSeconds(2);

    public static ProcessStartInfo CreateStartInfo(string binary, string? workingDirectory, IEnumerable<string> arguments)
    {
        // Sem shell e com cada argumento separado: nada do que vem de automações é interpretado por um shell.
        var command = ExecutableLocator.Prepare(binary, arguments);
        var info = new ProcessStartInfo(command.FileName)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        if (workingDirectory is not null)
            info.WorkingDirectory = workingDirectory;
        foreach (var argument in command.Arguments)
            info.ArgumentList.Add(argument);

        return info;
    }

    /// <summary>Encerra o processo e todos os seus descendentes (o Claude Code lança comandos e subprocessos).</summary>
    public static void KillTree(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // Já terminou entre a checagem e o kill.
        }
    }

    /// <summary>Roda um comando curto e devolve tudo o que ele imprimiu. O stdin é fechado de imediato.</summary>
    public static async Task<CliResult> RunToCompletionAsync(
        string binary,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        Process? process;
        try
        {
            process = Process.Start(CreateStartInfo(binary, workingDirectory: null, arguments));
        }
        catch (Win32Exception)
        {
            return CliResult.NotStarted;
        }

        if (process is null)
            return CliResult.NotStarted;

        using (process)
        {
            process.StandardInput.Close();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            var standardOutput = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
            var standardError = process.StandardError.ReadToEndAsync(CancellationToken.None);

            var timedOut = false;
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException)
            {
                KillTree(process);
                if (cancellationToken.IsCancellationRequested)
                    throw;
                timedOut = true;
            }

            await Task.WhenAny(Task.WhenAll(standardOutput, standardError), Task.Delay(DrainGrace, CancellationToken.None));

            return new CliResult(
                Started: true,
                ExitCode: timedOut || !process.HasExited ? -1 : process.ExitCode,
                StandardOutput: standardOutput.IsCompletedSuccessfully ? standardOutput.Result : string.Empty,
                StandardError: standardError.IsCompletedSuccessfully ? standardError.Result : string.Empty,
                TimedOut: timedOut);
        }
    }
}
