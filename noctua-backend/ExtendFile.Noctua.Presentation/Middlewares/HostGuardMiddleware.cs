using ExtendFile.Noctua.Presentation.Extensions;
using ExtendFile.Noctua.Presentation.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ExtendFile.Noctua.Presentation.Middlewares;

/// <summary>
/// Proteção contra DNS rebinding (RN-P09): um site malicioso pode apontar o próprio domínio para
/// 127.0.0.1, mas o navegador continua enviando o domínio dele em <c>Host</c>. Só
/// <c>127.0.0.1:porta</c>, <c>localhost:porta</c> e o nome local fixo <c>noctua.localhost:porta</c> passam.
/// </summary>
public class HostGuardMiddleware
{
    public const string HostNotAllowedCode = "Host.NotAllowed";

    private readonly RequestDelegate _next;
    private readonly HashSet<string> _allowedHosts;

    public HostGuardMiddleware(RequestDelegate next, IOptions<HostSettings> settings)
    {
        _next = next;
        var port = settings.Value.Port;
        _allowedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            $"127.0.0.1:{port}",
            $"localhost:{port}",
            $"{HostSettings.LocalName}:{port}"
        };
    }

    public Task Invoke(HttpContext context)
    {
        if (_allowedHosts.Contains(context.Request.Host.Value ?? string.Empty))
            return _next(context);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = ProblemDetailsFactoryExtension.TitleFor(StatusCodes.Status400BadRequest),
            Detail = $"O Noctua só aceita requisições para 127.0.0.1, localhost ou {HostSettings.LocalName} na porta configurada."
        }.WithDefaults(HostNotAllowedCode, context);

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }
}
