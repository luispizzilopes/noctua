using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;

/// <summary>Expira as aprovações vencidas e avisa as que faltam até 1 h (RN-S09). Disparado pelo <c>ApprovalExpirationJob</c>.</summary>
public record ExpireApprovalsCommand : IRequest<ErrorOr<ExpireApprovalsResult>>;

/// <param name="AutoApproved">Aprovações cujo prazo venceu e que seguiram sozinhas pela política da ligação (RN-S26).</param>
public record ExpireApprovalsResult(int Expired, int Warned, int AutoApproved = 0);
