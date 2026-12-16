using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.Application.Modules.ModelProfile.UseCases.GetSuggestedModels;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.GetSuggestedModels;

public class GetSuggestedModelsQueryHandler : IRequestHandler<GetSuggestedModelsQuery, ErrorOr<SuggestedModelsResponse>>
{
    private readonly GetSuggestedModelsUseCase _useCase;

    public GetSuggestedModelsQueryHandler(GetSuggestedModelsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<SuggestedModelsResponse>> Handle(GetSuggestedModelsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
