using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.HttpStep.Commands;
using ExtendFile.Noctua.Application.Modules.HttpStep.Requests;
using ExtendFile.Noctua.Application.Modules.HttpStep.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/http-steps")]
[ApiVersion("1.0")]
[ApiController]
public class HttpStepController : ControllerBase
{
    private readonly IMediator _mediator;

    public HttpStepController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Testa uma requisição HTTP com dados de exemplo, sem salvar a etapa nem criar execução. Obedece à política de destino e aos
    /// limites da etapa, e fora de GET exige <c>confirmed: true</c>. Request e response voltam mascarados.
    /// </summary>
    [HttpPost("preview")]
    [ProducesResponseType(typeof(HttpStepPreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Preview([FromBody] HttpStepPreviewRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new PreviewHttpStepCommand(request), cancellationToken);
        return result.ToActionResult(this);
    }
}
