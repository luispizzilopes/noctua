using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Organization.Commands;
using ExtendFile.Noctua.Application.Modules.Organization.Queries;
using ExtendFile.Noctua.Application.Modules.Organization.Requests;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>Pastas para organizar automações (até 3 níveis). Excluir uma pasta nunca exclui automações.</summary>
[Route("api/v{version:apiVersion}/folders")]
[ApiVersion("1.0")]
[ApiController]
public class FolderController : ControllerBase
{
    private readonly IMediator _mediator;

    public FolderController(IMediator mediator) => _mediator = mediator;

    /// <summary>A árvore de pastas, com quantas automações há em cada uma (e nas subpastas) e quantas estão sem pasta</summary>
    [HttpGet]
    [ProducesResponseType(typeof(FolderTreeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => (await _mediator.Send(new ListFoldersQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Cria uma pasta na raiz ou dentro de outra; o nome é único dentro da pasta pai (409) e o limite é de 3 níveis (400)</summary>
    [HttpPost]
    [ProducesResponseType(typeof(FolderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateFolderRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateFolderCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>Renomeia a pasta; o caminho das subpastas acompanha</summary>
    [HttpPut("{id:guid}/name")]
    [ProducesResponseType(typeof(FolderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Rename(Guid id, [FromBody] RenameFolderRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RenameFolderCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Move a pasta (com as subpastas) para outra pasta ou para a raiz; recusa ciclo (409) e passar de 3 níveis (400)</summary>
    [HttpPut("{id:guid}/parent")]
    [ProducesResponseType(typeof(FolderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Move(Guid id, [FromBody] MoveFolderRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new MoveFolderCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui a pasta: as automações e subpastas dela sobem para a pasta pai (ou a raiz); devolve quantas subiram</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(typeof(DeleteFolderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteFolderCommand(id), cancellationToken)).ToActionResult(this);
}
