using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.GetAutomation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Queries.GetAutomation;

public class GetAutomationQueryHandler : IRequestHandler<GetAutomationQuery, ErrorOr<AutomationResponse>>
{
    private readonly GetAutomationUseCase _useCase;

    public GetAutomationQueryHandler(GetAutomationUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<AutomationResponse>> Handle(GetAutomationQuery query, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(query.Id, cancellationToken);
}
