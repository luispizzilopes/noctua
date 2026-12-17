using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Dashboard;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/dashboard")]
[ApiVersion("1.0")]
[ApiController]
public class DashboardController : ControllerBase
{
    private readonly IMediator _mediator;

    public DashboardController(IMediator mediator) => _mediator = mediator;

    /// <summary>A tela inicial numa consulta: execuções das últimas 24 h por estado, aprovações pendentes, falhas recentes, próximas 5 execuções, fila (e pausa por limite de uso), Claude Code e disponibilidade</summary>
    [HttpGet]
    [ProducesResponseType(typeof(DashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
        => (await _mediator.Send(new GetDashboardQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Consumo dos últimos 7 ou 30 dias, por automação e por modelo: execuções por estado, duração, tokens e, com chave de API, custo estimado</summary>
    [HttpGet("usage")]
    [ProducesResponseType(typeof(UsageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Usage([FromQuery] int days = 7, [FromQuery] Guid? automationId = null, CancellationToken cancellationToken = default)
        => (await _mediator.Send(new GetUsageQuery(days, automationId), cancellationToken)).ToActionResult(this);
}
