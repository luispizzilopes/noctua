using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunResult;

/// <summary>O resultado final de uma execução que terminou (RN-E02).</summary>
public record GetRunResultQuery(Guid RunId) : IRequest<ErrorOr<RunResult>>;

public class GetRunResultQueryHandler : IRequestHandler<GetRunResultQuery, ErrorOr<RunResult>>
{
    private readonly UseCases.GetRunResult.GetRunResultUseCase _useCase;

    public GetRunResultQueryHandler(UseCases.GetRunResult.GetRunResultUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResult>> Handle(GetRunResultQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.RunId, cancellationToken);
}
