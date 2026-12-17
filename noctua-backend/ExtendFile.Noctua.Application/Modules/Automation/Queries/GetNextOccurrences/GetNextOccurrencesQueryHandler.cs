using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.GetNextOccurrences;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.GetNextOccurrences;

public class GetNextOccurrencesQueryHandler : IRequestHandler<GetNextOccurrencesQuery, ErrorOr<NextOccurrencesResponse>>
{
    private readonly GetNextOccurrencesUseCase _useCase;

    public GetNextOccurrencesQueryHandler(GetNextOccurrencesUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<NextOccurrencesResponse>> Handle(GetNextOccurrencesQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.AutomationId, cancellationToken);
}
