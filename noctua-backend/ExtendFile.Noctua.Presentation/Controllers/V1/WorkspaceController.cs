using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Workspace.Commands.CreateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Commands.DeleteWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Commands.UpdateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Queries.GetWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Queries.ListWorkspaces;
using ExtendFile.Noctua.Application.Modules.Workspace.Requests.CreateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Requests.UpdateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/workspaces")]
[ApiVersion("1.0")]
[ApiController]
public class WorkspaceController : ControllerBase
{
    private readonly IMediator _mediator;

    public WorkspaceController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista os espaços de trabalho, indicando se cada pasta ainda está disponível</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<WorkspaceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ListWorkspacesQuery(pagination), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Detalha um espaço de trabalho</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(WorkspaceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetWorkspaceQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Cadastra uma pasta ou repositório git. Recusa pastas sensíveis (pasta pessoal, chaves, credenciais,
    /// sistema, dados do Noctua) mesmo quando chegam por link simbólico.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(WorkspaceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateWorkspaceRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new CreateWorkspaceCommand(request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Atualiza um espaço de trabalho (documento completo; o caminho é verificado de novo)</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(WorkspaceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateWorkspaceRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new UpdateWorkspaceCommand(id, request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Exclui um espaço de trabalho; recusado (409) se alguma automação ativa o usa</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeleteWorkspaceCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
