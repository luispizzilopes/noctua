using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Organization.Commands;
using ExtendFile.Noctua.Application.Modules.Organization.Queries;
using ExtendFile.Noctua.Application.Modules.Organization.Requests;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>Cadastro de etiquetas das automações. Não diferencia maiúsculas e minúsculas; as etiquetas nascem ao serem usadas.</summary>
[Route("api/v{version:apiVersion}/tags")]
[ApiVersion("1.0")]
[ApiController]
public class TagController : ControllerBase
{
    private readonly IMediator _mediator;

    public TagController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista as etiquetas com cor e a quantidade de automações; serve também ao autocomplete</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TagResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => (await _mediator.Send(new ListTagsQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Renomeia e/ou define a cor (#RRGGBB; texto vazio remove); um nome equivalente ao de outra etiqueta é 409 (mescle)</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(TagResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTagRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new UpdateTagCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Mescla esta etiqueta na de destino: as automações passam a ter a de destino, sem duplicar, e esta deixa de existir</summary>
    [HttpPost("{id:guid}/merge")]
    [ProducesResponseType(typeof(TagResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Merge(Guid id, [FromBody] MergeTagRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new MergeTagCommand(id, request), cancellationToken)).ToActionResult(this);
}
