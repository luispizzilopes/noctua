using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;

namespace ExtendFile.Noctua.Infrastructure.Services.Paths;

/// <summary>
/// Abre o seletor de pastas do sistema: AppleScript no macOS, PowerShell no Windows e zenity/kdialog no Linux.
/// O Noctua roda na máquina da própria pessoa (127.0.0.1), então a janela abre na tela dela.
/// </summary>
public class FolderPickerService : IFolderPicker
{
    private const string Prompt = "Escolha a pasta ou o repositório";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    public async Task<ErrorOr<string?>> PickAsync(CancellationToken cancellationToken = default)
    {
        if (OperatingSystem.IsMacOS())
            return await RunAsync("osascript", ["-e", $"POSIX path of (choose folder with prompt \"{Prompt}\")"], cancellationToken);

        if (OperatingSystem.IsWindows())
        {
            const string script = "Add-Type -AssemblyName System.Windows.Forms; " +
                                  "$d = New-Object System.Windows.Forms.FolderBrowserDialog; " +
                                  $"$d.Description = '{Prompt}'; " +
                                  "if ($d.ShowDialog() -eq 'OK') { [Console]::Out.Write($d.SelectedPath) }";
            return await RunAsync("powershell", ["-NoProfile", "-STA", "-Command", script], cancellationToken);
        }

        var zenity = await RunAsync("zenity", ["--file-selection", "--directory", $"--title={Prompt}"], cancellationToken);
        if (!zenity.IsError || zenity.FirstError != WorkspaceErrors.FolderPickerUnavailable)
            return zenity;
        return await RunAsync("kdialog", ["--getexistingdirectory", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)], cancellationToken);
    }

    private static async Task<ErrorOr<string?>> RunAsync(string binary, string[] arguments, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(binary)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        Process? process;
        try
        {
            process = Process.Start(info);
        }
        catch (Win32Exception)
        {
            return WorkspaceErrors.FolderPickerUnavailable;
        }
        if (process is null)
            return WorkspaceErrors.FolderPickerUnavailable;

        using (process)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);
            try
            {
                var output = await process.StandardOutput.ReadToEndAsync(timeout.Token);
                await process.WaitForExitAsync(timeout.Token);

                // Cancelar a janela sai com código diferente de zero (osascript: 1, zenity: 1) e sem caminho.
                var path = output.Trim();
                if (process.ExitCode != 0 || path.Length == 0)
                    return (string?)null;

                // O AppleScript devolve a pasta com "/" no fim; a raiz ("/") fica como está.
                var trimmed = path.TrimEnd('/', '\\');
                return trimmed.Length > 0 ? trimmed : path;
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
                cancellationToken.ThrowIfCancellationRequested();
                return (string?)null;
            }
        }
    }
}
