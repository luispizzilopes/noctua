using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Callback.UseCases;

public sealed record ExpireCallbacksResult(int Expired, int Followed, int Warned);

/// <summary>
/// Encerra as esperas de callback cujo prazo venceu, com a ação da etapa (expirar ou seguir com <c>sem_resposta</c>), e avisa as que
/// faltam 1 hora (RN-H32, RN-H43). Rodar duas vezes, ou junto com uma chamada que chega, não duplica: a transição Pendente → Expirada
/// é única e a versão do <c>Run</c> serializa quem chega primeiro. Ao iniciar, as que venceram com a instância desligada saem já.
/// </summary>
public class ExpireCallbacksUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly ILoggerManager _logger;

    public ExpireCallbacksUseCase(IUnitOfWork unitOfWork, IClock clock, ILoggerManager logger)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _logger = logger.ForContext<ExpireCallbacksUseCase>();
    }

    public async Task<ErrorOr<ExpireCallbacksResult>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var ids = await _unitOfWork.RunRepository.ListCallbackWaitingIdsAsync(now + StepCallback.WarnBefore, cancellationToken);

        int expired = 0, followed = 0, warned = 0;
        foreach (var id in ids)
        {
            try
            {
                var run = await _unitOfWork.RunRepository.GetByIdAsync(id, cancellationToken);
                var wait = run?.PendingCallbackWait;
                if (run is null || wait is null)
                    continue;

                if (wait.ExpiresAtUtc <= now)
                {
                    var follow = wait.FollowOnExpire;
                    if (run.ExpireCallback(now).IsError)
                        continue;

                    await _unitOfWork.CommitAsync(cancellationToken);
                    expired++;
                    followed += follow ? 1 : 0;
                }
                else if (run.WarnCallbackExpiring(StepCallback.WarnBefore, now))
                {
                    await _unitOfWork.CommitAsync(cancellationToken);
                    warned++;
                }
            }
            catch (ConcurrencyConflictException)
            {
                // O callback chegou (ou o usuário prorrogou ou cancelou) no mesmo instante: o que chegou primeiro vale (RN-H38).
                _logger.LogInfo("A espera de callback da execução {Run} mudou durante o vencimento; fica para a próxima volta.", id);
            }
        }

        return new ExpireCallbacksResult(expired, followed, warned);
    }
}
