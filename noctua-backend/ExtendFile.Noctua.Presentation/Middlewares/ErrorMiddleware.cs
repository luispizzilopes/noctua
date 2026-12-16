using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Presentation.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Middlewares;

/// <summary>
/// Última linha de defesa: exceções inesperadas viram 500 com ProblemDetails genérico.
/// O detalhe (mensagem e stack trace) fica só no log local.
/// </summary>
public class ErrorMiddleware
{
    public const string UnexpectedCode = "InternalServerError";

    private readonly RequestDelegate _next;
    private readonly ILoggerManager _logger;

    public ErrorMiddleware(RequestDelegate next, ILoggerManager logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task Invoke(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // Cliente desistiu da requisição; nada a responder.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado em {Method} {Path} (trace {TraceId})",
                context.Request.Method, context.Request.Path.Value ?? string.Empty, context.TraceIdentifier);

            if (context.Response.HasStarted)
                throw;

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = ProblemDetailsFactoryExtension.TitleFor(StatusCodes.Status500InternalServerError),
                Detail = "Consulte o log local da instância para mais detalhes."
            }.WithDefaults(UnexpectedCode, context);

            context.Response.Clear();
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
        }
    }
}
