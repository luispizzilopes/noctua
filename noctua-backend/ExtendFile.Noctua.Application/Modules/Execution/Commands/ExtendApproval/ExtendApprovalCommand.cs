using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ExtendApproval;

public record ExtendApprovalCommand(Guid RunId, ExtendApprovalRequest Request) : IRequest<ErrorOr<RunResponse>>;
