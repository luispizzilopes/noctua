using ExtendFile.Noctua.Presentation.Extensions;
using ExtendFile.Noctua.Presentation.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ExtendFile.Noctua.Presentation.Filters;

/// <summary>
/// Recusa (403) requisições vindas de páginas de outros sites. Sem <c>Origin</c> (curl, scripts,
/// o próprio navegador em navegação direta) a requisição passa; com <c>Origin</c>, o host precisa
/// ser <c>127.0.0.1</c>, <c>localhost</c> ou <c>noctua.localhost</c> (qualquer porta, para o Vite em desenvolvimento).
/// Usado na configuração inicial, a única rota que não exige token.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class LocalOriginOnlyAttribute : ActionFilterAttribute
{
    public const string OriginNotAllowedCode = "Origin.NotAllowed";
    private static readonly string[] LocalHosts = ["127.0.0.1", "localhost", HostSettings.LocalName];

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var origin = context.HttpContext.Request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin) || IsLocalOrigin(origin))
            return;

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = ProblemDetailsFactoryExtension.TitleFor(StatusCodes.Status403Forbidden),
            Detail = "Esta operação só pode ser feita pela interface local do Noctua."
        }.WithDefaults(OriginNotAllowedCode, context.HttpContext);

        context.Result = new ObjectResult(problem)
        {
            StatusCode = StatusCodes.Status403Forbidden,
            ContentTypes = { "application/problem+json" }
        };
    }

    private static bool IsLocalOrigin(string origin)
        => Uri.TryCreate(origin, UriKind.Absolute, out var uri)
           && uri.Scheme is "http" or "https"
           && LocalHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
}
