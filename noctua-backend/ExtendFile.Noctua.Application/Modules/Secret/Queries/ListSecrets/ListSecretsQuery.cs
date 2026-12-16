using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Secret.Queries.ListSecrets;

public record ListSecretsQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<SecretResponse>>>;
