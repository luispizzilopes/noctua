using ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>
/// Tique do agendador (30 s): hoje acorda as execuções em espera cujo horário chegou. add-trigger-scheduling acrescenta
/// o disparo dos gatilhos vencidos ao mesmo tique.
/// </summary>
public class SchedulerJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly BackgroundJobsSettings _settings;
    private readonly ILoggerManager _logger;

    public SchedulerJob(IServiceScopeFactory scopes, BackgroundJobsSettings settings, ILoggerManager logger)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = logger.ForContext<SchedulerJob>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, _settings.SchedulerIntervalSeconds)));

        do
        {
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new WakeWaitingRunsCommand(), stoppingToken);
                if (result.IsError)
                    _logger.LogError("Falha ao acordar as execuções em espera: {Erro}", result.FirstError.Description);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Falha no tique do agendador.");
            }
        }
        while (await WaitNextAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitNextAsync(PeriodicTimer timer, CancellationToken cancellationToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
