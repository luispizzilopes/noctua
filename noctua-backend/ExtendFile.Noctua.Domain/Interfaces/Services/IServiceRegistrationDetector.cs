namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <param name="Registered">A instância está registrada para iniciar com o sistema (launchd no macOS, systemd de usuário no Linux) (RN-L07).</param>
/// <param name="Mechanism">"launchd" ou "systemd"; nulo em sistemas sem suporte.</param>
public sealed record ServiceRegistration(bool Registered, string? Mechanism, string? Detail);

public interface IServiceRegistrationDetector
{
    Task<ServiceRegistration> DetectAsync(CancellationToken cancellationToken = default);
}
