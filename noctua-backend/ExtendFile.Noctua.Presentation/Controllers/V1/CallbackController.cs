using System.Net;
using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Callback.Commands;
using ExtendFile.Noctua.Application.Modules.Callback.Requests;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Presentation.Callbacks;
using ExtendFile.Noctua.Presentation.Filters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>
/// A <b>única</b> rota fora do token Bearer além da configuração inicial e da sessão (RN-H36, ADR-14): recebe o callback de um serviço
/// externo, validada só pelo token de uso único da espera. Devolve sempre <c>EmptyResult</c> com o status já posto na resposta, para nenhum
/// filtro (nem o mapeamento de erros do <c>[ApiController]</c>) acrescentar <c>ProblemDetails</c> com o que a requisição trouxe. Toda rejeição (token inexistente, consumido, expirado, cancelado, assinatura
/// inválida, método não aceito) é a <b>mesma</b> resposta, sem corpo; só o corpo grande (413) e o excesso de chamadas (429) diferem,
/// e nenhum depende do token. Sem CORS e sem eco do que foi recebido.
/// </summary>
[Route("api/v{version:apiVersion}/callbacks")]
[ApiVersion("1.0")]
[ApiController]
[AllowAnonymous]
[PublicCallbackEndpoint]
public class CallbackController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly CallbackRateLimiter _limiter;

    public CallbackController(IMediator mediator, IUnitOfWork unitOfWork, CallbackRateLimiter limiter)
    {
        _mediator = mediator;
        _unitOfWork = unitOfWork;
        _limiter = limiter;
    }

    /// <summary>Recebe o callback de um serviço externo; 202 sem corpo ao aceitar, resposta genérica para qualquer rejeição</summary>
    [AcceptVerbs("POST", "PUT", "GET", "DELETE", "PATCH", "HEAD", "OPTIONS", Route = "{token}")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Receive(string token, CancellationToken cancellationToken)
    {
        var settings = (await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken)).CallbackConfig;

        var origin = (HttpContext.Connection.RemoteIpAddress ?? IPAddress.None).ToString();
        if (!_limiter.TryAcquire(origin, CallbackToken.Hash(token), settings.MaxPerOriginPerMinute, settings.MaxPerTokenPerMinute))
            return Plain(StatusCodes.Status429TooManyRequests);

        // Outros métodos e a pré-checagem de CORS recebem a mesma rejeição genérica, sem nenhum cabeçalho de CORS.
        if (!HttpMethods.IsPost(Request.Method) && !HttpMethods.IsPut(Request.Method))
            return Rejected();

        if (Request.ContentLength > settings.MaxBodyBytes)
            return Plain(StatusCodes.Status413PayloadTooLarge);

        var body = await ReadBodyAsync(settings.MaxBodyBytes, cancellationToken);
        if (body is null)
            return Plain(StatusCodes.Status413PayloadTooLarge);

        var headers = Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);
        var query = Request.Query.ToDictionary(q => q.Key, q => q.Value.ToString(), StringComparer.Ordinal);

        var result = await _mediator.Send(
            new ReceiveCallbackCommand(new ReceiveCallbackRequest(token, body, Request.ContentType, headers, query)), cancellationToken);

        return result.IsError ? Rejected() : Plain(StatusCodes.Status202Accepted);
    }

    /// <summary>Lê no máximo o limite da instância; passou disso, devolve nulo sem consumir o token.</summary>
    private async Task<byte[]?> ReadBodyAsync(int limit, CancellationToken cancellationToken)
    {
        var feature = HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false })
            feature.MaxRequestBodySize = limit;

        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await Request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > limit)
                return null;

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    /// <summary>A resposta genérica e idêntica para qualquer rejeição (RN-H36): mesmo status, nenhum corpo, nenhum cabeçalho a mais.</summary>
    private IActionResult Rejected() => Plain(StatusCodes.Status404NotFound);

    private EmptyResult Plain(int status)
    {
        Response.StatusCode = status;
        Response.ContentLength = 0;
        return new EmptyResult();
    }
}
