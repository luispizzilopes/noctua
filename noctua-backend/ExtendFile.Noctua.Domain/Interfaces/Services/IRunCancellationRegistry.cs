namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>Os tokens de cancelamento das execuções que estão rodando uma etapa agora, por execução.</summary>
public interface IRunCancellationRegistry
{
    /// <summary>Registra a execução e devolve um token que cancela quando <see cref="Cancel"/> for chamado ou <paramref name="parent"/> cancelar.</summary>
    CancellationToken Register(Guid runId, CancellationToken parent);

    /// <summary>Sinaliza o cancelamento; falso se a execução não está rodando uma etapa neste processo.</summary>
    bool Cancel(Guid runId);

    void Unregister(Guid runId);
}
