using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetMcpServers;

public record GetMcpServersQuery : IRequest<ErrorOr<McpServersResponse>>;
