using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.ResumePoll;

/// <summary>
/// Devolve à fila uma espera de consulta (RN-H23, RN-H25). A transição Aguardando → Na fila é feita pelo agregado com um único
/// commit e a versão otimista do <c>Run</c>: quem chega depois (o job e o usuário ao mesmo tempo) encontra a execução fora de
/// Aguardando e é recusado, então nunca há duas consultas para a mesma espera.
/// </summary>
public class ResumePollUseCase : IUseCase
{
    /// <summary>Quem pediu "Consultar agora": a instância é de uma pessoa só (RN-P09).</summary>
    public const string ManualUser = "usuário local";

    private static readonly TimeSpan ManualMinInterval = TimeSpan.FromSeconds(StepPolling.MinIntervalSeconds);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly ILoggerManager _logger;

    public ResumePollUseCase(IUnitOfWork unitOfWork, IClock clock, ILoggerManager logger)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger.ForContext<ResumePollUseCase>();
    }

    public async Task<ErrorOr<Success>> ExecuteAsync(Guid runId, bool manual, Guid? stepRunId, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;

        if (stepRunId is { } id && run.OpenPollStep?.Id != id)
            return RunErrors.NotWaitingForPoll;

        var resumed = run.ResumePoll(_clock.UtcNow, manual, manual ? ManualUser : null, ManualMinInterval);
        if (resumed.IsError)
            return resumed.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success;
    }

    /// <returns>Quantas esperas voltaram à fila.</returns>
    public async Task<ErrorOr<int>> ResumeDueAsync(CancellationToken cancellationToken = default)
    {
        var due = await _unitOfWork.RunRepository.ListPollDueIdsAsync(_clock.UtcNow, cancellationToken);

        var resumed = 0;
        foreach (var runId in due)
        {
            try
            {
                if (!(await ExecuteAsync(runId, manual: false, stepRunId: null, cancellationToken)).IsError)
                    resumed++;
            }
            catch (ConcurrencyConflictException)
            {
                // Outra retomada (o usuário em "Consultar agora") chegou primeiro: a consulta sai por ela.
                _logger.LogInfo("A espera de consulta da execução {Run} já foi retomada por outra chamada.", runId);
            }
        }

        return resumed;
    }
}
