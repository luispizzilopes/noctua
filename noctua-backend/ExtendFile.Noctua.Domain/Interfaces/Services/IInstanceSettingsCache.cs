namespace ExtendFile.Noctua.Domain.Interfaces.Services;

public interface IInstanceSettingsCache
{
    /// <summary>Descarta a cópia em cache; a próxima leitura volta ao banco.</summary>
    void Invalidate();
}
