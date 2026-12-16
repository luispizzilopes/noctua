using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.CreateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.DeleteModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.SetDefaultModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Commands.UpdateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.GetModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.GetSuggestedModels;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Queries.ListModelProfiles;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.CreateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.UpdateModelProfile;
using ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/model-profiles")]
[ApiVersion("1.0")]
[ApiController]
public class ModelProfileController : ControllerBase
{
    private readonly IMediator _mediator;

    public ModelProfileController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista os perfis de modelo, indicando qual é o padrão da instância</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<ModelProfileResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ListModelProfilesQuery(pagination), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Apelidos de modelo aceitos pelo Claude Code instalado (não há lista fixa). Vazio se o CLI não está disponível;
    /// o campo de modelo do perfil continua aceitando texto livre, validado pelo teste de modelo.
    /// </summary>
    [HttpGet("suggested-models")]
    [ProducesResponseType(typeof(SuggestedModelsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SuggestedModels(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetSuggestedModelsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Detalha um perfil de modelo</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ModelProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetModelProfileQuery(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Cria um perfil de modelo. Só o provedor "anthropic" é aceito; o reserva precisa diferir do principal</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ModelProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateModelProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new CreateModelProfileCommand(request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Atualiza um perfil de modelo (documento completo)</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ModelProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateModelProfileRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new UpdateModelProfileCommand(id, request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Define o perfil como padrão da instância; o anterior deixa de ser</summary>
    [HttpPut("{id:guid}/default")]
    [ProducesResponseType(typeof(ModelProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SetDefault(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new SetDefaultModelProfileCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Exclui um perfil; recusado (409) se for o padrão ou se alguma automação ou etapa o usa</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeleteModelProfileCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }
}
