using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.GetSuggestedModels;

public record GetSuggestedModelsQuery : IRequest<ErrorOr<SuggestedModelsResponse>>;
