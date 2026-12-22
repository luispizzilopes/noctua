using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Presentation.Callbacks;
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
    public const string RejectedCode = "RequestRejected";
    public const string TooLargeCode = "RequestEntityTooLarge";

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
        catch (BadHttpRequestException ex) when (!context.Response.HasStarted)
        {
            // Requisição malformada ou grande demais (ex.: definição de automação acima de 1 MB): erro do cliente, não do servidor.
            _logger.LogWarn(ex, "Requisição recusada em {Method} {Path}: {Reason}",
                context.Request.Method, CallbackPaths.Mask(context.Request.Path.Value), ex.Message);

            var tooLarge = ex.StatusCode == StatusCodes.Status413PayloadTooLarge;
            var problem = new ProblemDetails
            {
                Status = ex.StatusCode,
                Title = ProblemDetailsFactoryExtension.TitleFor(ex.StatusCode),
                Detail = tooLarge ? "O corpo da requisição passa do tamanho máximo permitido para este endereço." : "A requisição está malformada."
            }.WithDefaults(tooLarge ? TooLargeCode : RejectedCode, context);

            context.Response.Clear();
            context.Response.StatusCode = ex.StatusCode;
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Erro inesperado em {Method} {Path} (trace {TraceId})",
                context.Request.Method, CallbackPaths.Mask(context.Request.Path.Value), context.TraceIdentifier);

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
