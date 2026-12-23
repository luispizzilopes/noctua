using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Notification.Commands;
using ExtendFile.Noctua.Application.Modules.Notification.Queries;
using ExtendFile.Noctua.Application.Modules.Notification.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Notification;
using ExtendFile.Noctua.Domain.Modules.Notification.Enums;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>A central de notificações (RN-N01 a RN-N12). Os avisos ao vivo chegam pelo hub: <c>NotificationCreated</c> (com <c>alert</c>), <c>NotificationUpdated</c> e <c>NotificationsRead</c>.</summary>
[Route("api/v{version:apiVersion}/notifications")]
[ApiVersion("1.0")]
[ApiController]
public class NotificationController : ControllerBase
{
    private readonly IMediator _mediator;

    public NotificationController(IMediator mediator) => _mediator = mediator;

    /// <summary>Lista as notificações, da mais recente para a mais antiga, com filtros por tipo, prioridade, automação e lida/não lida</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<NotificationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] NotificationType? type, [FromQuery] NotificationPriority? priority, [FromQuery] Guid? automationId,
        [FromQuery] bool? read, [FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListNotificationsQuery(new NotificationFilter(type, priority, automationId, read), pagination), cancellationToken))
            .ToActionResult(this);

    /// <summary>Quantas notificações ainda não foram lidas (o contador da central)</summary>
    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken)
        => (await _mediator.Send(new GetUnreadCountQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Marca uma notificação como lida</summary>
    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new MarkNotificationReadCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Marca todas as notificações como lidas; as telas conectadas recebem o evento <c>NotificationsRead</c></summary>
    [HttpPost("read-all")]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
        => (await _mediator.Send(new MarkAllNotificationsReadCommand(), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui uma notificação da central; o que ela avisava (aprovação, execução, automação) não muda. As telas conectadas recebem <c>NotificationsDeleted</c></summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteNotificationCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Exclui todas as notificações da central, sem olhar filtros. As telas conectadas recebem <c>NotificationsDeleted</c></summary>
    [HttpDelete]
    [ProducesResponseType(typeof(UnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteAll(CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteAllNotificationsCommand(), cancellationToken)).ToActionResult(this);

    /// <summary>Executa uma ação da notificação (aprovar, rejeitar, reexecutar, reativar, executar agora) pelas mesmas regras da ação feita em outra tela; depois dela a notificação fica resolvida</summary>
    // "action" é nome reservado de rota do MVC: o parâmetro se chama notificationAction.
    [HttpPost("{id:guid}/actions/{notificationAction}")]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Act(Guid id, NotificationAction notificationAction, [FromBody] ResolveActionRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ResolveNotificationActionCommand(id, notificationAction, request ?? new ResolveActionRequest()), cancellationToken)).ToActionResult(this);
}
