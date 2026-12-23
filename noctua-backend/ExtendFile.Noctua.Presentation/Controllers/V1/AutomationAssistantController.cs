using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.Conversations;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>
/// Conversas gravadas com o assistente de automações (RN-I14 a RN-I21). O servidor guarda as mensagens, o alvo (criar ou editar uma
/// automação) e o estado de cada proposta; uma proposta só pode ser aplicada uma vez.
/// </summary>
[Route("api/v{version:apiVersion}/assistant/conversations")]
[ApiVersion("1.0")]
[ApiController]
public class AutomationAssistantController : ControllerBase
{
    private readonly IMediator _mediator;

    public AutomationAssistantController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista as conversas, da mais recente para a mais antiga (sem as mensagens)</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<ConversationSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List([FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListConversationsQuery(pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Abre uma conversa com todas as mensagens, propostas e caminhos já validados</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ConversationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetConversationQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Cria uma conversa de criação ou ligada a uma automação existente (o alvo não muda depois da primeira mensagem)</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ConversationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateConversationRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateConversationCommand(request ?? new CreateConversationRequest()), cancellationToken)).ToActionResult(this);

    /// <summary>Renomeia a conversa</summary>
    [HttpPatch("{id:guid}")]
    [ProducesResponseType(typeof(ConversationSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Rename(Guid id, [FromBody] RenameConversationRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RenameConversationCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui a conversa; as automações criadas ou editadas por ela permanecem</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteConversationCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Um turno da conversa: grava a mensagem e a resposta (pergunta ou proposta já validada com o resumo para revisão). Cancelar a
    /// requisição encerra o Claude e nada é gravado. Consome o uso do Claude Code da conta.
    /// </summary>
    [HttpPost("{id:guid}/messages")]
    [ProducesResponseType(typeof(ConversationExchangeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SendMessage(Guid id, [FromBody] SendConversationMessageRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new SendConversationMessageCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Valida um caminho (existe, pasta ou repositório git, não é pasta sensível), grava na conversa e devolve só fatos</summary>
    [HttpPost("{id:guid}/paths/validate")]
    [ProducesResponseType(typeof(PathFactsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ValidatePath(Guid id, [FromBody] ValidateConversationPathRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ValidateConversationPathCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Tira um caminho da conversa</summary>
    [HttpDelete("{id:guid}/paths/{key}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RemovePath(Guid id, string key, CancellationToken cancellationToken)
        => (await _mediator.Send(new RemoveConversationPathCommand(id, key), cancellationToken)).ToActionResult(this);

    /// <summary>Descarta uma proposta pendente: nada é criado nem alterado</summary>
    [HttpPost("{id:guid}/messages/{messageId:guid}/discard")]
    [ProducesResponseType(typeof(ConversationMessageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Discard(Guid id, Guid messageId, CancellationToken cancellationToken)
        => (await _mediator.Send(new DiscardProposalCommand(id, messageId), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Aplica a proposta: cria a automação como rascunho (nunca ativa) ou edita a automação-alvo. Vale uma única vez por proposta:
    /// repetir responde 409 e não altera nada. Nome existente exige <c>newName</c> (cria cópia, nunca substitui).
    /// </summary>
    [HttpPost("{id:guid}/messages/{messageId:guid}/apply")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Apply(Guid id, Guid messageId, [FromBody] ApplyProposalRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ApplyProposalCommand(id, messageId, request ?? new ApplyProposalRequest()), cancellationToken)).ToActionResult(this);
}
