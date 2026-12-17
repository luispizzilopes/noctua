using ErrorOr;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Abre o seletor de pastas nativo do sistema (Finder, Explorer…) na máquina em que o Noctua roda.</summary>
public interface IFolderPicker
{
    /// <summary>O caminho escolhido, ou nulo se a pessoa cancelou. Erro se o sistema não tem seletor disponível.</summary>
    Task<ErrorOr<string?>> PickAsync(CancellationToken cancellationToken = default);
}
