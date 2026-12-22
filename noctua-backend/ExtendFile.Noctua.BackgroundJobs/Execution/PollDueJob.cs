using ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumePoll;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>
/// A cada 5 s devolve à fila as esperas de polling cuja próxima consulta venceu (RN-H23). O job de atrasos (30 s) é grosso
/// demais para um intervalo mínimo de 5 s. Sem regra própria: só envia o command; sem esperas, a consulta indexada volta vazia.
/// </summary>
public class PollDueJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly BackgroundJobsSettings _settings;
    private readonly ILoggerManager _logger;

    public PollDueJob(IServiceScopeFactory scopes, BackgroundJobsSettings settings, ILoggerManager logger)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = logger.ForContext<PollDueJob>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, _settings.PollDueIntervalSeconds)));

        try
        {
            do
            {
                try
                {
                    await using var scope = _scopes.CreateAsyncScope();
                    var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new ResumeDuePollsCommand(), stoppingToken);
                    if (result.IsError)
                        _logger.LogError("Falha ao retomar as consultas vencidas: {Erro}", result.FirstError.Description);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogError(exception, "Falha no tique das consultas de polling.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Encerrando.
        }
    }
}
