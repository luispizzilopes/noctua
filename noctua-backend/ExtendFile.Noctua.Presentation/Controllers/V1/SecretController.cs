using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Secret.Commands.CreateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Commands.DeleteSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Commands.UpdateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Queries.GetSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Queries.ListSecrets;
using ExtendFile.Noctua.Application.Modules.Secret.Requests.CreateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Requests.UpdateSecret;
using ExtendFile.Noctua.Application.Modules.Secret.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>Cofre local de segredos. Nenhuma resposta devolve valores, nem cifrados.</summary>
[Route("api/v{version:apiVersion}/secrets")]
[ApiVersion("1.0")]
[ApiController]
public class SecretController : ControllerBase
{
    private readonly IMediator _mediator;

    public SecretController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista os segredos (nome, descrição, datas e se estão legíveis)</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<SecretResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ListSecretsQuery(pagination), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Detalha um segredo (sem o valor)</summary>
    [HttpGet("{name}")]
    [ProducesResponseType(typeof(SecretResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(string name, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetSecretQuery(name), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Cadastra um segredo; o valor é cifrado e nunca mais devolvido</summary>
    [HttpPost]
    [ProducesResponseType(typeof(SecretResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateSecretRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new CreateSecretCommand(request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Substitui o valor e/ou a descrição; o que não for enviado é mantido</summary>
    [HttpPut("{name}")]
    [ProducesResponseType(typeof(SecretResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(string name, [FromBody] UpdateSecretRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new UpdateSecretCommand(name, request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Exclui um segredo; recusado (409) se alguma automação ativa o referencia</summary>
    [HttpDelete("{name}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(string name, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new DeleteSecretCommand(name), cancellationToken);
        return result.ToActionResult(this);
    }
}
