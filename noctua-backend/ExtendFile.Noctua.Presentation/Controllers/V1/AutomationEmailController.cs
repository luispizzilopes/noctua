using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Email.Commands;
using ExtendFile.Noctua.Application.Modules.Email.Queries;
using ExtendFile.Noctua.Application.Modules.Email.Requests;
using ExtendFile.Noctua.Application.Modules.Email.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>O e-mail que a automação envia quando uma execução termina (modelo ou mensagem simples). Não é versionado com a definição.</summary>
[Route("api/v{version:apiVersion}/automations/{automationId:guid}/email")]
[ApiVersion("1.0")]
[ApiController]
public class AutomationEmailController : ControllerBase
{
    private readonly IMediator _mediator;

    public AutomationEmailController(IMediator mediator) => _mediator = mediator;

    /// <summary>Devolve a configuração de e-mail da automação (404 se não houver)</summary>
    [HttpGet]
    [ProducesResponseType(typeof(AutomationEmailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid automationId, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetAutomationEmailQuery(automationId), cancellationToken)).ToActionResult(this);

    /// <summary>Cria ou substitui a configuração. Use um modelo (<c>templateId</c>) ou uma mensagem simples (<c>message</c>), não os dois</summary>
    [HttpPut]
    [ProducesResponseType(typeof(AutomationEmailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Save(Guid automationId, [FromBody] AutomationEmailRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new SaveAutomationEmailCommand(automationId, request), cancellationToken)).ToActionResult(this);

    /// <summary>Remove o envio de e-mail da automação</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Remove(Guid automationId, CancellationToken cancellationToken)
        => (await _mediator.Send(new RemoveAutomationEmailCommand(automationId), cancellationToken)).ToActionResult(this);
}
