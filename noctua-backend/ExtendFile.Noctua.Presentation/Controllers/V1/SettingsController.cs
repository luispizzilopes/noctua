using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateHttpHosts;
using ExtendFile.Noctua.Application.Modules.Settings.Commands.UpdateSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Queries.GetHttpHosts;
using ExtendFile.Noctua.Application.Modules.Settings.Queries.GetSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateHttpHosts;
using ExtendFile.Noctua.Application.Modules.Settings.Requests.UpdateSettings;
using ExtendFile.Noctua.Application.Modules.Settings.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/settings")]
[ApiVersion("1.0")]
[ApiController]
public class SettingsController : ControllerBase
{
    private readonly IMediator _mediator;

    public SettingsController(IMediator mediator) => _mediator = mediator;

    /// <summary>Configurações globais da instância: fuso, limites, retenções, silêncio e resumo diário</summary>
    [HttpGet]
    [ProducesResponseType(typeof(SettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetSettingsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Substitui as configurações da instância (documento completo)</summary>
    [HttpPut]
    [ProducesResponseType(typeof(SettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update([FromBody] UpdateSettingsRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new UpdateSettingsCommand(request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Hosts de rede interna que as etapas HTTP podem alcançar (RN-H11)</summary>
    [HttpGet("http-hosts")]
    [ProducesResponseType(typeof(HttpHostsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetHttpHosts(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetHttpHostsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Substitui a lista de hosts permitidos às etapas HTTP: só host e porta opcional, sem esquema nem caminho</summary>
    [HttpPut("http-hosts")]
    [ProducesResponseType(typeof(HttpHostsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateHttpHosts([FromBody] UpdateHttpHostsRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new UpdateHttpHostsCommand(request), cancellationToken);
        return result.ToActionResult(this);
    }
}
