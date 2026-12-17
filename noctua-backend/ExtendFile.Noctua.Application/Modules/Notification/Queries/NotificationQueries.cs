using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Notification.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Notification;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Notification.Queries;

/// <summary>A central: paginada, da mais recente para a mais antiga, com filtros por tipo, prioridade, automação e lida/não lida (RN-N01, RN-N03).</summary>
public record ListNotificationsQuery(NotificationFilter Filter, PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<NotificationResponse>>>;

public record GetUnreadCountQuery : IRequest<ErrorOr<UnreadCountResponse>>;

public record GetNotificationSettingsQuery(Guid AutomationId) : IRequest<ErrorOr<NotificationSettingsResponse>>;

public class NotificationQueryHandlers :
    IRequestHandler<ListNotificationsQuery, ErrorOr<PaginedResult<NotificationResponse>>>,
    IRequestHandler<GetUnreadCountQuery, ErrorOr<UnreadCountResponse>>,
    IRequestHandler<GetNotificationSettingsQuery, ErrorOr<NotificationSettingsResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public NotificationQueryHandlers(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<PaginedResult<NotificationResponse>>> Handle(ListNotificationsQuery query, CancellationToken cancellationToken)
    {
        var page = await _unitOfWork.NotificationRepository.ListAsync(query.Filter, query.Pagination, cancellationToken);
        return new PaginedResult<NotificationResponse>
        {
            Items = page.Items.Select(NotificationResponse.From).ToList(),
            TotalCount = page.TotalCount, Page = page.Page, PageSize = page.PageSize
        };
    }

    public async Task<ErrorOr<UnreadCountResponse>> Handle(GetUnreadCountQuery query, CancellationToken cancellationToken)
        => new UnreadCountResponse(await _unitOfWork.NotificationRepository.CountUnreadAsync(cancellationToken));

    public async Task<ErrorOr<NotificationSettingsResponse>> Handle(GetNotificationSettingsQuery query, CancellationToken cancellationToken)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(query.AutomationId, cancellationToken);
        return automation is null ? AutomationErrors.NotFound : NotificationSettingsResponse.From(automation, _clock.UtcNow);
    }
}
