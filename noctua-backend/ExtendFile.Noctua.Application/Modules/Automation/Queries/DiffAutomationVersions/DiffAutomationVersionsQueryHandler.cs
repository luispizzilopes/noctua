using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.DiffAutomationVersions;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.DiffAutomationVersions;

public class DiffAutomationVersionsQueryHandler : IRequestHandler<DiffAutomationVersionsQuery, ErrorOr<IReadOnlyList<DiffEntry>>>
{
    private readonly DiffAutomationVersionsUseCase _useCase;

    public DiffAutomationVersionsQueryHandler(DiffAutomationVersionsUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<IReadOnlyList<DiffEntry>>> Handle(DiffAutomationVersionsQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Id, query.From, query.To, cancellationToken);
}
