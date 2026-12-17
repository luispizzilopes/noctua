using ExtendFile.Noctua.Application.Modules.Notification.Commands;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>A cada minuto pede o resumo do fim do silêncio e o diário (RN-N08, RN-N12). Sem regra própria: só envia o command.</summary>
public class NotificationDigestJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly BackgroundJobsSettings _settings;
    private readonly ILoggerManager _logger;

    public NotificationDigestJob(IServiceScopeFactory scopes, BackgroundJobsSettings settings, ILoggerManager logger)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = logger.ForContext<NotificationDigestJob>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, _settings.NotificationDigestIntervalSeconds)));

        try
        {
            do
            {
                try
                {
                    await using var scope = _scopes.CreateAsyncScope();
                    var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new BuildDigestCommand(), stoppingToken);
                    if (result.IsError)
                        _logger.LogError("Falha ao montar os resumos de notificação: {Erro}", result.FirstError.Description);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogError(exception, "Falha no tique dos resumos de notificação.");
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
