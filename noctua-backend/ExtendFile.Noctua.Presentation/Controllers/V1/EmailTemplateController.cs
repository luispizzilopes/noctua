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

/// <summary>Modelos de e-mail (texto simples ou HTML) que as automações podem usar no envio.</summary>
[Route("api/v{version:apiVersion}/email-templates")]
[ApiVersion("1.0")]
[ApiController]
public class EmailTemplateController : ControllerBase
{
    private readonly IMediator _mediator;

    public EmailTemplateController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista os modelos de e-mail</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<EmailTemplateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListEmailTemplatesQuery(pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Detalha um modelo de e-mail</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(EmailTemplateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetEmailTemplateQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Cadastra um modelo. Marcadores: {automacao}, {execucao.estado|motivo|resumo|data|hora|duracao|id}, {etapas.chave.campo}, {variaveis.nome}</summary>
    [HttpPost]
    [ProducesResponseType(typeof(EmailTemplateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] EmailTemplateRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateEmailTemplateCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>Altera um modelo; as automações que o usam passam a enviar a versão nova</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(EmailTemplateResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(Guid id, [FromBody] EmailTemplateRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new UpdateEmailTemplateCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui o modelo; recusado (409) se alguma automação o usa</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteEmailTemplateCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Mostra o assunto e o corpo com dados de exemplo, sem salvar</summary>
    [HttpPost("preview")]
    [ProducesResponseType(typeof(EmailPreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Preview([FromBody] PreviewEmailTemplateRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new PreviewEmailTemplateCommand(request), cancellationToken)).ToActionResult(this);
}
