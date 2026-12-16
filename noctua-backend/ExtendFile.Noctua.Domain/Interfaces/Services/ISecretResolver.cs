using ErrorOr;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

public interface ISecretResolver
{
    /// <summary>
    /// Valores atuais dos segredos pedidos, lidos do cofre no momento da chamada (nunca em cache).
    /// Referência a segredo inexistente ou ilegível é erro de configuração e cita o nome.
    /// </summary>
    Task<ErrorOr<IReadOnlyDictionary<string, string>>> ResolveAsync(
        IEnumerable<string> names,
        CancellationToken cancellationToken = default);
}
