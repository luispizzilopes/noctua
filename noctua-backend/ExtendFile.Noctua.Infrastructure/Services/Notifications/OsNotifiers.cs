using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Notifications;

/// <summary>Roda um programa local com argumentos separados (sem shell). Trocável nos testes.</summary>
public delegate Task OsCommandRunner(string program, IReadOnlyList<string> arguments, CancellationToken cancellationToken);

public static class OsCommand
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static async Task RunAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(program)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        try
        {
            using var process = Process.Start(info);
            if (process is null)
                return;

            process.StandardInput.Close();
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(Timeout);
            try
            {
                await process.WaitForExitAsync(limit.Token);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            }
        }
        catch (Win32Exception)
        {
            // O programa não existe nesta máquina (sem notify-send, por exemplo): sem alerta nativo, sem erro.
        }
    }
}

/// <summary>macOS: <c>osascript -e 'display notification ...'</c>. Na primeira vez o sistema pede permissão de notificações.</summary>
public sealed class MacOsNotifier : IOsNotifier
{
    private readonly OsCommandRunner _run;

    public MacOsNotifier(OsCommandRunner? run = null)
    {
        _run = run ?? OsCommand.RunAsync;
    }

    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken = default)
        => _run("osascript", ["-e", $"display notification \"{Escape(message)}\" with title \"{Escape(title)}\""], cancellationToken);

    /// <summary>Texto seguro dentro de uma string do AppleScript: sem aspas nem barras soltas, sem quebras de linha nem controles.</summary>
    public static string Escape(string text)
    {
        var clean = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            clean.Append(c switch
            {
                '\\' => "\\\\",
                '"' => "\\\"",
                _ when char.IsControl(c) => ' ',
                _ => c.ToString()
            });
        }

        return clean.ToString();
    }
}

/// <summary>Linux: <c>notify-send</c>, com <c>--</c> para o título nunca virar uma opção.</summary>
public sealed class LinuxNotifier : IOsNotifier
{
    private readonly OsCommandRunner _run;

    public LinuxNotifier(OsCommandRunner? run = null)
    {
        _run = run ?? OsCommand.RunAsync;
    }

    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken = default)
        => _run("notify-send", ["--app-name=Noctua", "--", Clean(title), Clean(message)], cancellationToken);

    private static string Clean(string text) => new(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
}

/// <summary>
/// Windows: toast do sistema por <c>powershell -EncodedCommand</c>. Título e mensagem nunca entram no código do script: vão em
/// Base64 (só caracteres seguros) e são decodificados pelo próprio script, então aspas, <c>$(...)</c> e quebras de linha são
/// só texto.
/// </summary>
public sealed class WindowsNotifier : IOsNotifier
{
    // O toast precisa de um AppId; o do próprio PowerShell é registrado em todo Windows 10/11.
    private const string AppId = "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\WindowsPowerShell\\v1.0\\powershell.exe";

    private readonly OsCommandRunner _run;

    public WindowsNotifier(OsCommandRunner? run = null)
    {
        _run = run ?? OsCommand.RunAsync;
    }

    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken = default)
        => _run("powershell", ["-NoProfile", "-NonInteractive", "-EncodedCommand", Encode(title, message)], cancellationToken);

    /// <summary>O script do toast, já em Base64 UTF-16 como o <c>-EncodedCommand</c> exige.</summary>
    public static string Encode(string title, string message)
    {
        static string B64(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text ?? string.Empty));

        var script = $$"""
            $ErrorActionPreference = 'Stop'
            $title = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{{B64(title)}}'))
            $message = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('{{B64(message)}}'))
            [void][Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime]
            [void][Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime]
            $xml = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)
            $nodes = $xml.GetElementsByTagName('text')
            [void]$nodes.Item(0).AppendChild($xml.CreateTextNode($title))
            [void]$nodes.Item(1).AppendChild($xml.CreateTextNode($message))
            $toast = [Windows.UI.Notifications.ToastNotification]::new($xml)
            [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('{{AppId}}').Show($toast)
            """;

        return Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
    }
}

/// <summary>Demais plataformas: sem alerta nativo.</summary>
public sealed class NullOsNotifier : IOsNotifier
{
    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public static class OsNotifierFactory
{
    public static IOsNotifier ForCurrentSystem()
        => OperatingSystem.IsMacOS() ? new MacOsNotifier()
            : OperatingSystem.IsLinux() ? new LinuxNotifier()
            : OperatingSystem.IsWindows() ? new WindowsNotifier()
            : new NullOsNotifier();
}
