using ErrorOr;
using ExtendFile.Noctua.Domain.Exceptions;
using MediatR;

namespace ExtendFile.Noctua.Application.Behaviors;

/// <summary>
/// Repete a operação quando outra gravação concorrente alterou o mesmo agregado.
/// Esgotadas as novas tentativas, responde <c>Error.Conflict</c> (409).
/// </summary>
public class RetryOnConcurrencyBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public const int MaxRetries = 3;
    public const string ConflictCode = "Concurrency.Conflict";

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        for (var retry = 0; ; retry++)
        {
            try
            {
                return await next(cancellationToken);
            }
            catch (ConcurrencyConflictException) when (retry < MaxRetries)
            {
            }
            catch (ConcurrencyConflictException) when (typeof(IErrorOr).IsAssignableFrom(typeof(TResponse)))
            {
                return (dynamic)Error.Conflict(
                    ConflictCode,
                    "O registro foi alterado por outra operação ao mesmo tempo. Tente novamente.");
            }
        }
    }
}
