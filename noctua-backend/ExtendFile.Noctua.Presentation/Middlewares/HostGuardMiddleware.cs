using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Presentation.Extensions;
using ExtendFile.Noctua.Presentation.Filters;
using ExtendFile.Noctua.Presentation.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ExtendFile.Noctua.Presentation.Middlewares;

/// <summary>
/// Proteção contra DNS rebinding (RN-P09): um site malicioso pode apontar o próprio domínio para
/// 127.0.0.1, mas o navegador continua enviando o domínio dele em <c>Host</c>. Só
/// <c>127.0.0.1:porta</c>, <c>localhost:porta</c> e o nome local fixo <c>noctua.internal:porta</c> passam. A única exceção é o <c>Host</c> da URL
/// pública base, aceito <b>somente</b> na rota de callback (marcada por <see cref="PublicCallbackEndpointAttribute"/>): um nome apontado
/// para 127.0.0.1 por DNS rebinding só alcança a rota que exige o token (RN-H36, ADR-14). O middleware roda depois do roteamento, que é
/// quem sabe qual endpoint a requisição alcança.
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

    public async Task Invoke(HttpContext context)
    {
        var host = context.Request.Host.Value ?? string.Empty;
        if (_allowedHosts.Contains(host) || await IsPublicHostOnCallbackAsync(context, host))
        {
            await _next(context);
            return;
        }

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = ProblemDetailsFactoryExtension.TitleFor(StatusCodes.Status400BadRequest),
            Detail = $"O Noctua só aceita requisições para 127.0.0.1, localhost ou {HostSettings.LocalName} na porta configurada."
        }.WithDefaults(HostNotAllowedCode, context);

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }

    /// <summary>O <c>Host</c> público só vale para o endpoint de callback; o resto da API, o hub e a interface nunca o aceitam.</summary>
    private static async Task<bool> IsPublicHostOnCallbackAsync(HttpContext context, string host)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<PublicCallbackEndpointAttribute>() is null)
            return false;

        var unitOfWork = context.RequestServices.GetRequiredService<IUnitOfWork>();
        var settings = await unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(context.RequestAborted);
        return settings.CallbackConfig.PublicHost is { } publicHost && string.Equals(publicHost, host, StringComparison.OrdinalIgnoreCase);
    }
}
