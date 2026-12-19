using System.ComponentModel;
using System.Diagnostics;
using ExtendFile.Noctua.Domain.Interfaces.Services;

namespace ExtendFile.Noctua.Infrastructure.Services.Notifications;

/// <summary>Roda um comando e devolve o código de saída e a saída. Trocável nos testes.</summary>
public delegate Task<(int ExitCode, string Output)> CommandProbe(string program, IReadOnlyList<string> arguments, CancellationToken cancellationToken);

/// <summary>
/// Diz se a instância inicia com o sistema (RN-L07): no macOS pelo agente do launchd instalado em <c>~/Library/LaunchAgents</c>; no
/// Linux pela unidade do systemd de usuário em <c>~/.config/systemd/user</c>, que também precisa estar habilitada; no Windows pela
/// tarefa agendada "Noctua" (ao fazer logon), que precisa existir e estar habilitada.
/// </summary>
public sealed class ServiceRegistrationDetector : IServiceRegistrationDetector
{
    public const string LaunchdLabel = "dev.noctua";
    public const string SystemdUnit = "noctua";
    public const string ScheduledTaskName = "Noctua";
    public const string ScheduledTaskMechanism = "tarefa agendada";

    private readonly string _home;
    private readonly string _platform;
    private readonly CommandProbe _probe;

    /// <param name="platform">"macos", "linux", "windows" ou outro; por padrão, o sistema atual.</param>
    public ServiceRegistrationDetector(string? home = null, string? platform = null, CommandProbe? probe = null)
    {
        _home = home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _platform = platform ?? (OperatingSystem.IsMacOS() ? "macos" : OperatingSystem.IsLinux() ? "linux" : OperatingSystem.IsWindows() ? "windows" : "other");
        _probe = probe ?? RunAsync;
    }

    public string LaunchAgentFile => Path.Combine(_home, "Library", "LaunchAgents", LaunchdLabel + ".plist");
    public string SystemdUnitFile => Path.Combine(_home, ".config", "systemd", "user", SystemdUnit + ".service");

    public async Task<ServiceRegistration> DetectAsync(CancellationToken cancellationToken = default)
    {
        switch (_platform)
        {
            case "macos":
                // O agente tem RunAtLoad: a existência do arquivo já garante o início no próximo login.
                return File.Exists(LaunchAgentFile)
                    ? new ServiceRegistration(true, "launchd", LaunchAgentFile)
                    : new ServiceRegistration(false, "launchd", "O agente do launchd não está instalado.");

            case "linux":
                if (!File.Exists(SystemdUnitFile))
                    return new ServiceRegistration(false, "systemd", "A unidade do systemd de usuário não está instalada.");

                try
                {
                    var (exit, output) = await _probe("systemctl", ["--user", "is-enabled", SystemdUnit], cancellationToken);
                    return exit == 0 && output.Trim() == "enabled"
                        ? new ServiceRegistration(true, "systemd", SystemdUnitFile)
                        : new ServiceRegistration(false, "systemd", $"A unidade está instalada, mas {output.Trim()}.");
                }
                catch (Win32Exception)
                {
                    // Sem systemctl para perguntar: vale a unidade instalada.
                    return new ServiceRegistration(true, "systemd", SystemdUnitFile);
                }

            case "windows":
                return await DetectScheduledTaskAsync(cancellationToken);

            default:
                return new ServiceRegistration(false, null, "Este sistema não tem suporte para iniciar o Noctua automaticamente.");
        }
    }

    // "schtasks /Query /XML" sai com 0 se a tarefa existe; tarefa desabilitada traz <Enabled>false</Enabled> nas configurações.
    private async Task<ServiceRegistration> DetectScheduledTaskAsync(CancellationToken cancellationToken)
    {
        try
        {
            var (exit, output) = await _probe("schtasks", ["/Query", "/TN", ScheduledTaskName, "/XML"], cancellationToken);
            if (exit != 0)
                return new ServiceRegistration(false, ScheduledTaskMechanism, "A tarefa agendada do Noctua não está instalada.");

            return output.Contains("<Enabled>false</Enabled>", StringComparison.OrdinalIgnoreCase)
                ? new ServiceRegistration(false, ScheduledTaskMechanism, "A tarefa agendada do Noctua está instalada, mas desabilitada.")
                : new ServiceRegistration(true, ScheduledTaskMechanism, $"Tarefa agendada \"{ScheduledTaskName}\" (ao fazer logon).");
        }
        catch (Win32Exception)
        {
            return new ServiceRegistration(false, ScheduledTaskMechanism, "Não foi possível consultar o Agendador de Tarefas do Windows.");
        }
    }

    private static async Task<(int, string)> RunAsync(string program, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        using var process = Process.Start(info) ?? throw new Win32Exception("Não foi possível iniciar o processo.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        var output = await process.StandardOutput.ReadToEndAsync(limit.Token);
        await process.WaitForExitAsync(limit.Token);
        return (process.ExitCode, output);
    }
}
