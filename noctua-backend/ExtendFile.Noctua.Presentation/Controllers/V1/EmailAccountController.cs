using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Email.Commands;
using ExtendFile.Noctua.Application.Modules.Email.Queries;
using ExtendFile.Noctua.Application.Modules.Email.Requests;
using ExtendFile.Noctua.Application.Modules.Email.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>Contas de e-mail (servidor SMTP) usadas pelas automações para enviar mensagens. Nenhuma resposta devolve a senha.</summary>
[Route("api/v{version:apiVersion}/email-accounts")]
[ApiVersion("1.0")]
[ApiController]
public class EmailAccountController : ControllerBase
{
    private readonly IMediator _mediator;

    public EmailAccountController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista as contas de e-mail (sem a senha)</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<EmailAccountResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListEmailAccountsQuery(pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Detalha uma conta de e-mail (sem a senha)</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(EmailAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetEmailAccountQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Cadastra uma conta; a senha é cifrada e nunca mais devolvida</summary>
    [HttpPost]
    [ProducesResponseType(typeof(EmailAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] EmailAccountRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateEmailAccountCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>Altera a conta; senha ausente mantém a atual, senha vazia a remove</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(EmailAccountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(Guid id, [FromBody] EmailAccountRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new UpdateEmailAccountCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui a conta; recusado (409) se alguma automação a usa</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteEmailAccountCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Envia uma mensagem de teste pela conta para conferir servidor, porta e login</summary>
    [HttpPost("{id:guid}/test")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Test(Guid id, [FromBody] TestEmailAccountRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new TestEmailAccountCommand(id, request), cancellationToken)).ToActionResult(this);
}
