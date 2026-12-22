using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.UseCases.ExpireApprovals;

public class ExpireApprovalsUseCase : IUseCase
{
    public static readonly TimeSpan WarningLead = TimeSpan.FromHours(1);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ExpireApprovalsUseCase(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<ExpireApprovalsResult>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = _clock.UtcNow;
        var waiting = await _unitOfWork.RunRepository.ListByStateAsync(RunState.AwaitingApproval, cancellationToken);

        int expired = 0, followed = 0, warned = 0;
        foreach (var run in waiting)
        {
            if (run.PendingApproval is not { } approval)
                continue;

            if (approval.ExpiresAtUtc <= now)
            {
                // A política vem copiada na aprovação (RN-A09); "seguir" reaproveita o caminho de uma aprovação manual (RN-S26).
                if (approval.OnExpire == ExpiryAction.Continue)
                {
                    if (!run.AutoApproveOnExpiry(now).IsError)
                        followed++;
                }
                else if (!run.ExpireApproval(now).IsError)
                {
                    expired++;
                }
            }
            else if (approval.ExpiresAtUtc - now <= WarningLead && run.WarnApprovalExpiring(now))
            {
                warned++;
            }
        }

        if (expired + followed + warned > 0)
            await _unitOfWork.CommitAsync(cancellationToken);

        return new ExpireApprovalsResult(expired, warned, followed);
    }
}
