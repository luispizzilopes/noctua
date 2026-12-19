namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <param name="Warnings">Avisos do sistema operacional que a pessoa pode resolver (ex.: caminhos longos desligados no Windows).</param>
/// <param name="ShellAvailable">Há o que os passos com comandos precisam: no Windows, o Git for Windows (Git Bash).</param>
/// <param name="ShellMessage">O que faltou, quando <paramref name="ShellAvailable"/> é falso.</param>
public sealed record PlatformCheck(IReadOnlyList<string> Warnings, bool ShellAvailable, string? ShellMessage);

/// <summary>O sistema operacional da instância e o que ele precisa para o Noctua funcionar bem (suporte ao Windows).</summary>
public interface IPlatformInfo
{
    /// <summary><c>windows</c>, <c>macos</c> ou <c>linux</c>.</summary>
    string OperatingSystem { get; }

    Task<PlatformCheck> CheckAsync(CancellationToken cancellationToken = default);
}
