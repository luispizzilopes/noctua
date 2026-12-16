using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.ValidateAccessToken;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace ExtendFile.Noctua.Presentation.Auth;

/// <summary>
/// Autentica pelo token local (<c>nct_...</c>) em <c>Authorization: Bearer</c>. O token na query
/// (<c>access_token</c>) só vale em <c>/hubs</c>, onde o navegador não consegue enviar cabeçalhos.
/// </summary>
public class LocalTokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "LocalToken";
    public const string UnauthorizedCode = "Auth.Unauthorized";
    public const string HubQueryParameter = "access_token";
    public static readonly PathString HubsPath = new("/hubs");

    private readonly IMediator _mediator;

    public LocalTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IMediator mediator) : base(options, logger, encoder)
    {
        _mediator = mediator;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = ReadToken();
        if (token is null)
            return AuthenticateResult.NoResult();

        var result = await _mediator.Send(new ValidateAccessTokenQuery(token), Context.RequestAborted);
        if (result.IsError)
            return AuthenticateResult.Fail(result.FirstError.Description);

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "noctua-owner")], SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = ProblemDetailsFactoryExtension.TitleFor(StatusCodes.Status401Unauthorized),
            Detail = "Informe o token de acesso local no cabeçalho Authorization: Bearer nct_..."
        }.WithDefaults(UnauthorizedCode, Context);

        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        await Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    }

    private string? ReadToken()
    {
        if (AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            && header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(header.Parameter))
        {
            return header.Parameter;
        }

        if (Request.Path.StartsWithSegments(HubsPath))
        {
            var fromQuery = Request.Query[HubQueryParameter].ToString();
            if (!string.IsNullOrWhiteSpace(fromQuery))
                return fromQuery;
        }

        return null;
    }
}
