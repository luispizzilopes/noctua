using ExtendFile.Noctua.Application.Modules.DataRetention;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>De hora em hora apaga o que passou da retenção (RN-E11, RN-N05). Sem regra própria: só envia o command.</summary>
public class RetentionCleanupJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly BackgroundJobsSettings _settings;
    private readonly ILoggerManager _logger;

    public RetentionCleanupJob(IServiceScopeFactory scopes, BackgroundJobsSettings settings, ILoggerManager logger)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = logger.ForContext<RetentionCleanupJob>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, _settings.RetentionCleanupIntervalSeconds)));

        try
        {
            do
            {
                try
                {
                    await using var scope = _scopes.CreateAsyncScope();
                    var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new CleanupRetentionCommand(), stoppingToken);
                    if (result.IsError)
                        _logger.LogError("Falha na limpeza de retenção: {Erro}", result.FirstError.Description);
                    else if (result.Value.RunsPurged + result.Value.NotificationsDeleted + result.Value.LeftoversRemoved > 0)
                        _logger.LogInfo("Retenção: {Execucoes} execução(ões), {Sobras} sobra(s) e {Notificacoes} notificação(ões) apagadas.",
                            result.Value.RunsPurged, result.Value.LeftoversRemoved, result.Value.NotificationsDeleted);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogError(exception, "Falha no tique da limpeza de retenção.");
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
