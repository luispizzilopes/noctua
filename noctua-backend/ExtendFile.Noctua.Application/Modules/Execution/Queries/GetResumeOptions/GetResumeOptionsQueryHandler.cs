using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.UseCases.GetResumeOptions;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetResumeOptions;

public class GetResumeOptionsQueryHandler : IRequestHandler<GetResumeOptionsQuery, ErrorOr<ResumeOptionsResponse>>
{
    private readonly GetResumeOptionsUseCase _useCase;

    public GetResumeOptionsQueryHandler(GetResumeOptionsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<ResumeOptionsResponse>> Handle(GetResumeOptionsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.RunId, cancellationToken);
}
