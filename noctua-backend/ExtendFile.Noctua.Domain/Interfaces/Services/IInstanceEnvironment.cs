namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Informações do ambiente em que a instância roda.</summary>
public interface IInstanceEnvironment
{
    /// <summary>Pasta de dados em uso (<c>~/.noctua</c> ou <c>NOCTUA_HOME</c>).</summary>
    string DataFolder { get; }
}
