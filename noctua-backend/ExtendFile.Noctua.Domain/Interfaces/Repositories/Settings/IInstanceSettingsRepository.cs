using ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Settings;

public interface IInstanceSettingsRepository
{
    /// <summary>Agregado rastreado, para alterar. Cria a linha padrão se ela não existir.</summary>
    Task<InstanceSettings> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Leitura para os demais módulos: cópia imutável, mantida em cache e invalidada quando
    /// as configurações são alteradas.
    /// </summary>
    Task<InstanceSettingsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
