using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Callback.Requests;
using ExtendFile.Noctua.Application.Modules.Callback.UseCases;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Callback.Commands;

/// <summary>
/// O callback que chegou à rota pública (RN-H36). <b>Sem validador de propósito</b>: um erro de validação diria algo sobre o token; toda
/// rejeição é a mesma resposta genérica.
/// </summary>
public record ReceiveCallbackCommand(ReceiveCallbackRequest Request) : IRequest<ErrorOr<Success>>;

public record SimulateCallbackCommand(Guid RunId, Guid StepRunId, SimulateCallbackRequest Request) : IRequest<ErrorOr<Success>>;

public record ExtendCallbackCommand(Guid RunId, ExtendCallbackRequest Request) : IRequest<ErrorOr<DateTime>>;

/// <summary>Vence e avisa as esperas de callback; disparado pelo <c>CallbackExpiryJob</c> a cada 30 s (RN-H32).</summary>
public record ExpireCallbacksCommand : IRequest<ErrorOr<ExpireCallbacksResult>>;

public class SimulateCallbackCommandValidator : AbstractValidator<SimulateCallbackCommand>
{
    public SimulateCallbackCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Envie o corpo do callback.");
        RuleFor(x => x.Request).Must(request => SimulateCallbackUseCase.SizeOf(request) <= 5 * 1024 * 1024)
            .When(x => x.Request is not null)
            .WithMessage("O corpo do callback manual passa do limite de 5 MB.");
    }
}

public class ExtendCallbackCommandValidator : AbstractValidator<ExtendCallbackCommand>
{
    public ExtendCallbackCommandValidator()
    {
        RuleFor(x => x.Request.Minutes).InclusiveBetween(1, 30 * 24 * 60)
            .WithMessage("Informe uma prorrogação de 1 minuto a 30 dias.");
    }
}

public class CallbackCommandsHandler :
    IRequestHandler<ReceiveCallbackCommand, ErrorOr<Success>>,
    IRequestHandler<SimulateCallbackCommand, ErrorOr<Success>>,
    IRequestHandler<ExtendCallbackCommand, ErrorOr<DateTime>>,
    IRequestHandler<ExpireCallbacksCommand, ErrorOr<ExpireCallbacksResult>>
{
    private readonly ReceiveCallbackUseCase _receive;
    private readonly SimulateCallbackUseCase _simulate;
    private readonly ExtendCallbackUseCase _extend;
    private readonly ExpireCallbacksUseCase _expire;

    public CallbackCommandsHandler(
        ReceiveCallbackUseCase receive, SimulateCallbackUseCase simulate, ExtendCallbackUseCase extend, ExpireCallbacksUseCase expire)
    {
        _receive = receive;
        _simulate = simulate;
        _extend = extend;
        _expire = expire;
    }

    public Task<ErrorOr<Success>> Handle(ReceiveCallbackCommand command, CancellationToken cancellationToken)
        => _receive.ExecuteAsync(command.Request, cancellationToken);

    public Task<ErrorOr<Success>> Handle(SimulateCallbackCommand command, CancellationToken cancellationToken)
        => _simulate.ExecuteAsync(command.RunId, command.StepRunId, command.Request, cancellationToken);

    public Task<ErrorOr<DateTime>> Handle(ExtendCallbackCommand command, CancellationToken cancellationToken)
        => _extend.ExecuteAsync(command.RunId, command.Request.Minutes, cancellationToken);

    public Task<ErrorOr<ExpireCallbacksResult>> Handle(ExpireCallbacksCommand command, CancellationToken cancellationToken)
        => _expire.ExecuteAsync(cancellationToken);
}
