using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceHealth;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/instance")]
[ApiVersion("1.0")]
[ApiController]
public class InstanceController : ControllerBase
{
    private readonly IMediator _mediator;

    public InstanceController(IMediator mediator) => _mediator = mediator;

    /// <summary>Indica se a instância está no ar</summary>
    [HttpGet("health")]
    [ProducesResponseType(typeof(InstanceHealthResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Health(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetInstanceHealthQuery(), cancellationToken);
        return result.ToActionResult(this);
    }
}
