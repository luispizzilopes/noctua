using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.Services;

/// <summary>
/// Cancelamento a qualquer momento (RN-E04). Execução parada (agendada, na fila, em espera, aguardando aprovação) termina
/// Cancelada na hora; a que está rodando uma etapa só recebe o pedido — o token interrompe o processo e quem executa
/// fecha a execução como Cancelada ao fim do passo. O sinal só sai depois do commit (<see cref="Signal"/>).
/// </summary>
public class RunCancellationService
{
    private readonly IClock _clock;
    private readonly IRunCancellationRegistry _registry;

    public RunCancellationService(IClock clock, IRunCancellationRegistry registry)
    {
        _clock = clock;
        _registry = registry;
    }

    /// <returns>Verdadeiro se a execução está rodando uma etapa e precisa do sinal depois do commit.</returns>
    public ErrorOr<bool> Cancel(Run run, string reason)
    {
        if (run.State == RunState.Running)
        {
            var requested = run.RequestCancellation(reason);
            return requested.IsError ? requested.Errors : true;
        }

        var result = run.Cancel(reason, _clock.UtcNow);
        return result.IsError ? result.Errors : false;
    }

    public void Signal(IEnumerable<Guid> runIds)
    {
        foreach (var id in runIds)
            _registry.Cancel(id);
    }
}
