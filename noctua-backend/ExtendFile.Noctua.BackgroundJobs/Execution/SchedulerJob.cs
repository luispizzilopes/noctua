using ExtendFile.Noctua.Application.Modules.Execution.Commands.EnqueueDueRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.WakeWaitingRuns;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>
/// Tique do agendador (30 s): primeiro acorda as execuções em espera cujo horário chegou e só depois dispara os gatilhos
/// vencidos, para que as que já esperavam não percam a vez para as novas (RN-G01).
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
                var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

                var woken = await mediator.Send(new WakeWaitingRunsCommand(), stoppingToken);
                if (woken.IsError)
                    _logger.LogError("Falha ao acordar as execuções em espera: {Erro}", woken.FirstError.Description);

                // Uma falha ao acordar não impede de disparar os gatilhos: são trabalhos independentes.
                var due = await mediator.Send(new EnqueueDueRunsCommand(), stoppingToken);
                if (due.IsError)
                    _logger.LogError("Falha ao disparar os gatilhos vencidos: {Erro}", due.FirstError.Description);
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
