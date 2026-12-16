namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Resultado dos testes de modelo feitos pelo usuário (RN-M03); a ativação recusa modelos que falharam no último teste.</summary>
public interface IModelTestHistory
{
    /// <summary>Modelos cujo último teste foi recusado pelo Claude Code.</summary>
    Task<IReadOnlySet<string>> GetFailedModelsAsync(CancellationToken cancellationToken = default);
}
