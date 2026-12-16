using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.ValidateAccessToken;

public record ValidateAccessTokenQuery(string Token) : IRequest<ErrorOr<Success>>;
