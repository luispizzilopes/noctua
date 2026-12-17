using ExtendFile.Noctua.Application.Modules.Execution.Commands.RecoverInterruptedRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ReprocessDeliveries;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>
/// Ao iniciar, antes do worker, envia a recuperação das execuções interrompidas e a reconstrução da fila (RN-L08).
/// Roda no <c>StartAsync</c> para terminar antes de os demais serviços começarem.
/// </summary>
public class StartupRecoveryJob : IHostedService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILoggerManager _logger;

    public StartupRecoveryJob(IServiceScopeFactory scopes, ILoggerManager logger)
    {
        _scopes = scopes;
        _logger = logger.ForContext<StartupRecoveryJob>();
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RecoverInterruptedRunsCommand(), cancellationToken);

            if (result.IsError)
                _logger.LogError("Falha ao recuperar as execuções interrompidas: {Erro}", result.FirstError.Description);
            else if (result.Value > 0)
                _logger.LogInfo("{Quantidade} execução(ões) interrompida(s) recuperada(s) ao iniciar.", result.Value);

            // O processo pode ter caído entre o fim de uma execução e a entrega da tarefa: refaz a entrega das últimas 24 h (idempotente).
            var delivered = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new ReprocessDeliveriesCommand(), cancellationToken);
            if (delivered.IsError)
                _logger.LogError("Falha ao reprocessar as entregas de resultado: {Erro}", delivered.FirstError.Description);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Falha ao recuperar as execuções interrompidas.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
