using ExtendFile.Noctua.Application.Modules.Callback.Commands;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>
/// A cada 30 s vence e avisa as esperas de callback (RN-H32, RN-H43). Sem regra própria: só envia o command. O primeiro tique sai
/// ao iniciar, então a espera que venceu com a instância desligada é encerrada logo, sem reenviar a requisição inicial (RN-L08).
/// </summary>
public class CallbackExpiryJob : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly BackgroundJobsSettings _settings;
    private readonly ILoggerManager _logger;

    public CallbackExpiryJob(IServiceScopeFactory scopes, BackgroundJobsSettings settings, ILoggerManager logger)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = logger.ForContext<CallbackExpiryJob>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, _settings.CallbackExpiryIntervalSeconds)));

        try
        {
            do
            {
                try
                {
                    await using var scope = _scopes.CreateAsyncScope();
                    var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new ExpireCallbacksCommand(), stoppingToken);
                    if (result.IsError)
                        _logger.LogError("Falha ao vencer as esperas de callback: {Erro}", result.FirstError.Description);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    _logger.LogError(exception, "Falha no tique das esperas de callback.");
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
