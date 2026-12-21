using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Application.Modules.Instance.UseCases.GetMcpServers;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Queries.GetMcpServers;

public class GetMcpServersQueryHandler : IRequestHandler<GetMcpServersQuery, ErrorOr<McpServersResponse>>
{
    private readonly GetMcpServersUseCase _useCase;

    public GetMcpServersQueryHandler(GetMcpServersUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<McpServersResponse>> Handle(GetMcpServersQuery request, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
