using ErrorOr;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.ListModelProfiles;

public record ListModelProfilesQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<ModelProfileResponse>>>;
