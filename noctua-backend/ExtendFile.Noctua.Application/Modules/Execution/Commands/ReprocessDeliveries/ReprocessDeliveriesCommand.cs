using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Commands.ReprocessDeliveries;

/// <summary>
/// Refaz a entrega das execuções que terminaram nas últimas 24 h: a entrega é idempotente, então só o que faltou é criado.
/// Cobre a queda do processo entre o fim da execução e a entrega da tarefa.
/// </summary>
public record ReprocessDeliveriesCommand : IRequest<ErrorOr<int>>;

public class ReprocessDeliveriesCommandHandler : IRequestHandler<ReprocessDeliveriesCommand, ErrorOr<int>>
{
    private readonly UseCases.ReprocessDeliveries.ReprocessDeliveriesUseCase _useCase;

    public ReprocessDeliveriesCommandHandler(UseCases.ReprocessDeliveries.ReprocessDeliveriesUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<int>> Handle(ReprocessDeliveriesCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(cancellationToken);
}
