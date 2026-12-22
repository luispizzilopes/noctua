using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;

namespace ExtendFile.Noctua.Application.Modules.Callback.UseCases;

/// <summary>Prorroga o prazo de uma espera de callback pendente, até o limite que a etapa permite (RN-H32, RN-S28).</summary>
public class ExtendCallbackUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ExtendCallbackUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    /// <returns>O novo prazo.</returns>
    public async Task<ErrorOr<DateTime>> ExecuteAsync(Guid runId, int minutes, CancellationToken cancellationToken = default)
    {
        var run = await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken);
        if (run is null)
            return RunErrors.NotFound;

        var extended = run.ExtendCallback(TimeSpan.FromMinutes(minutes), _clock.UtcNow);
        if (extended.IsError)
            return extended.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return run.CallbackWaits.Last(w => w.Status == Domain.Modules.Execution.Enums.CallbackStatus.Pending).ExpiresAtUtc;
    }
}
