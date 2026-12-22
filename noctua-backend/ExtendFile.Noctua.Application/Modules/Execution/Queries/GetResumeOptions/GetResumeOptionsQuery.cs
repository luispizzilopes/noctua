using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetResumeOptions;

public record GetResumeOptionsQuery(Guid RunId) : IRequest<ErrorOr<ResumeOptionsResponse>>;
