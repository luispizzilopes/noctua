using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;

/// <summary>Expira as aprovações vencidas e avisa as que faltam até 1 h (RN-S09). Disparado pelo <c>ApprovalExpirationJob</c>.</summary>
public record ExpireApprovalsCommand : IRequest<ErrorOr<ExpireApprovalsResult>>;

public record ExpireApprovalsResult(int Expired, int Warned);
