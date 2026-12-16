using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Domain.Interfaces.Services;

/// <summary>
/// Fila de execuções em memória, ordenada por prioridade e horário previsto (RN-L03) e reconstruída do banco ao iniciar.
/// Quem retira escolhe o primeiro item que pode rodar agora; os que ficam para trás mantêm a posição (RN-L02).
/// </summary>
public interface IRunQueue
{
    int Count { get; }

    /// <summary>Pausa global (limite de uso, RN-L04): nada sai da fila antes desse instante.</summary>
    DateTime? PausedUntilUtc { get; }

    /// <summary>Entra na fila; repetir a mesma execução não duplica.</summary>
    void Enqueue(QueuedRun item);

    bool Remove(Guid runId);

    void Clear();

    /// <summary>Retira o primeiro item, na ordem da fila, que <paramref name="canRun"/> aceita; falso se nenhum serve ou a fila está pausada.</summary>
    bool TryTake(Func<QueuedRun, bool> canRun, out QueuedRun? item);

    /// <summary>Pausa a fila até o instante informado; uma pausa já mais longa prevalece.</summary>
    void PauseUntil(DateTime resumeAtUtc);

    void ClearPause();

    /// <summary>Espera um novo item, uma pausa terminar ou o tempo dado passar, o que vier primeiro.</summary>
    Task WaitForChangeAsync(TimeSpan timeout, CancellationToken cancellationToken);

    IReadOnlyList<QueuedRun> Snapshot();
}
