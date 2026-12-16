using System.Diagnostics;
using ErrorOr;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using MediatR;

namespace ExtendFile.Noctua.Application.Behaviors;

public class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILoggerManager _logger;

    public LoggingBehavior(ILoggerManager logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        var response = await next(cancellationToken);
        stopwatch.Stop();

        if (response is IErrorOr { IsError: true } errorOr)
        {
            var codes = string.Join(", ", errorOr.Errors?.Select(e => e.Code) ?? []);
            _logger.LogWarn("{Request} terminou com erro em {ElapsedMs} ms: {Codes}", requestName, stopwatch.ElapsedMilliseconds, codes);
        }
        else
        {
            _logger.LogDebug("{Request} concluído em {ElapsedMs} ms", requestName, stopwatch.ElapsedMilliseconds);
        }

        return response;
    }
}
