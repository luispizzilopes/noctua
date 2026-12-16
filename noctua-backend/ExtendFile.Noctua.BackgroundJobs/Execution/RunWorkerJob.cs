using System.Collections.Concurrent;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.AdvanceRun;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunConcurrencyLimit;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ExtendFile.Noctua.BackgroundJobs.Execution;

/// <summary>
/// Consome a fila em memória: mantém até N execuções avançando ao mesmo tempo (N lido a cada volta, então mudar o limite
/// vale sem reiniciar, RN-L01) e deixa para trás, sem perder a posição, o que disputa um espaço de trabalho ocupado
/// (RN-L02) ou cuja automação já está rodando outra execução. Só envia <see cref="AdvanceRunCommand"/>.
/// </summary>
public class RunWorkerJob : BackgroundService
{
    private const int DefaultConcurrency = 2;
    private static readonly TimeSpan IdleWait = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopes;
    private readonly IRunQueue _queue;
    private readonly IWorkspaceLock _locks;
    private readonly ILoggerManager _logger;
    private readonly ConcurrentDictionary<Guid, byte> _runningAutomations = new();

    public RunWorkerJob(IServiceScopeFactory scopes, IRunQueue queue, IWorkspaceLock locks, ILoggerManager logger)
    {
        _scopes = scopes;
        _queue = queue;
        _locks = locks;
        _logger = logger.ForContext<RunWorkerJob>();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var running = new List<Task>();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                running.RemoveAll(task => task.IsCompleted);

                if (running.Count >= await GetLimitAsync(stoppingToken))
                {
                    await Task.WhenAny(running.Append(Task.Delay(IdleWait, stoppingToken)));
                    continue;
                }

                if (_queue.TryTake(CanRunNow, out var item) && item is not null)
                {
                    running.Add(RunAsync(item, stoppingToken));
                    continue;
                }

                await Task.WhenAny(running.Append(_queue.WaitForChangeAsync(IdleWait, stoppingToken)));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Falha no laço do worker de execuções.");
                await Task.Delay(IdleWait, CancellationToken.None);
            }
        }

        await Task.WhenAll(running);
    }

    private bool CanRunNow(QueuedRun item)
        => !_runningAutomations.ContainsKey(item.AutomationId)
           && (item.WorkspaceId is not { } workspace || _locks.IsFree(workspace, item.RunId));

    /// <summary>Avança um passo da execução com a trava do espaço de trabalho e da automação durante a etapa.</summary>
    private async Task RunAsync(QueuedRun item, CancellationToken stoppingToken)
    {
        _runningAutomations[item.AutomationId] = 0;
        if (item.WorkspaceId is { } workspace)
            _locks.TryAcquire(workspace, item.RunId);

        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new AdvanceRunCommand(item.RunId), stoppingToken);
            if (result.IsError)
                _logger.LogError("Falha ao avançar a execução {Run}: {Erro}", item.RunId, result.FirstError.Description);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            _logger.LogError(exception, "Falha ao avançar a execução {Run}; nova tentativa em instantes.", item.RunId);
            _ = RequeueLaterAsync(item, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Encerrando: a execução continua Em andamento no banco e a recuperação ao iniciar cuida dela.
        }
        finally
        {
            if (item.WorkspaceId is { } held)
                _locks.Release(held, item.RunId);
            _runningAutomations.TryRemove(item.AutomationId, out _);
        }
    }

    private async Task RequeueLaterAsync(QueuedRun item, CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(RetryDelay, stoppingToken);
            _queue.Enqueue(item);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task<int> GetLimitAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new GetRunConcurrencyLimitQuery(), cancellationToken);
        return result.IsError ? DefaultConcurrency : result.Value;
    }
}
