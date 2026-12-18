using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Formatting;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Notifications;

public interface INotificationQueries
{
    Task<IReadOnlyList<NotificationDto>> ListAsync(NotificationFilter filter, CancellationToken cancellationToken);
    Task<NotificationDto> GetAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<MessageNotificationDto>> ListMessageAsync(MessageNotificationFilter filter, CancellationToken cancellationToken);
    Task<MessageNotificationDto> GetMessageAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<GroupMessageNotificationDto>> ListGroupMessageAsync(GroupMessageNotificationFilter filter, CancellationToken cancellationToken);
    Task<GroupMessageNotificationDto> GetGroupMessageAsync(string id, CancellationToken cancellationToken);
}

/// <summary>
/// You only read notifications sent to you, or that you caused (the frontend looks those up by content to remove them
/// when you undo an action). Newest first.
/// </summary>
public sealed class NotificationQueries(IApplicationDbContext db, IViewerContext viewers) : INotificationQueries
{
    public async Task<IReadOnlyList<NotificationDto>> ListAsync(NotificationFilter filter, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = Visible(viewer);
        if (!string.IsNullOrWhiteSpace(filter.ReceiverId))
            query = query.Where(n => n.Recipients.Any(r => r.UserId == filter.ReceiverId));
        if (!string.IsNullOrWhiteSpace(filter.ContentId))
            query = query.Where(n => n.PostId == filter.ContentId || n.EventId == filter.ContentId);
        var notifications = await query.OrderByDescending(n => n.CreatedAtUtc).ThenBy(n => n.Id).ToListAsync(cancellationToken);
        return notifications.Select(n => ToDto(n, viewer.UserId)).ToList();
    }

    public async Task<NotificationDto> GetAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var notification = await Visible(viewer).SingleOrDefaultAsync(n => n.Id == id, cancellationToken)
            ?? throw new NotFoundException("Notification", id);
        return ToDto(notification, viewer.UserId);
    }

    public async Task<IReadOnlyList<MessageNotificationDto>> ListMessageAsync(MessageNotificationFilter filter, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = VisibleMessage(viewer);
        if (!string.IsNullOrWhiteSpace(filter.ReceiverId))
            query = query.Where(n => n.ReceiverId == filter.ReceiverId);
        var notifications = await query.OrderByDescending(n => n.CreatedAtUtc).ThenBy(n => n.Id).ToListAsync(cancellationToken);
        return notifications.Select(ToDto).ToList();
    }

    public async Task<MessageNotificationDto> GetMessageAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        return ToDto(await VisibleMessage(viewer).SingleOrDefaultAsync(n => n.Id == id, cancellationToken)
            ?? throw new NotFoundException("Message notification", id));
    }

    public async Task<IReadOnlyList<GroupMessageNotificationDto>> ListGroupMessageAsync(GroupMessageNotificationFilter filter,
        CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = VisibleGroupMessage(viewer);
        if (!string.IsNullOrWhiteSpace(filter.ReceiverId))
            query = query.Where(n => n.Recipients.Any(r => r.UserId == filter.ReceiverId));
        if (!string.IsNullOrWhiteSpace(filter.GroupId))
            query = query.Where(n => n.GroupId == filter.GroupId);
        var notifications = await query.OrderByDescending(n => n.CreatedAtUtc).ThenBy(n => n.Id).ToListAsync(cancellationToken);
        return notifications.Select(n => ToDto(n, viewer.UserId)).ToList();
    }

    public async Task<GroupMessageNotificationDto> GetGroupMessageAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var notification = await VisibleGroupMessage(viewer).SingleOrDefaultAsync(n => n.Id == id, cancellationToken)
            ?? throw new NotFoundException("Group message notification", id);
        return ToDto(notification, viewer.UserId);
    }

    private IQueryable<Notification> Visible(Viewer viewer) => db.Notifications.AsNoTracking().Include(n => n.Recipients)
        .Where(n => n.ActionById == viewer.UserId || n.Recipients.Any(r => r.UserId == viewer.UserId));

    private IQueryable<MessageNotification> VisibleMessage(Viewer viewer) => db.MessageNotifications.AsNoTracking()
        .Where(n => n.ReceiverId == viewer.UserId || n.SenderId == viewer.UserId);

    private IQueryable<GroupMessageNotification> VisibleGroupMessage(Viewer viewer) => db.GroupMessageNotifications.AsNoTracking()
        .Include(n => n.Recipients)
        .Where(n => n.SenderId == viewer.UserId || n.Recipients.Any(r => r.UserId == viewer.UserId));

    public static NotificationDto ToDto(Notification n, string viewerId)
    {
        var own = n.Recipients.FirstOrDefault(r => r.UserId == viewerId);
        var receivers = n.ActionById == viewerId
            ? n.Recipients.Select(r => r.UserId).OrderBy(r => r, StringComparer.Ordinal).ToList()
            : [viewerId];
        return new NotificationDto(n.Id, n.ContentId, n.ActionMessage, n.ActionById, n.ActionTo, receivers,
            own?.IsRead ?? false, n.Status, ApiFormats.Timestamp(n.CreatedAtUtc), ApiFormats.Timestamp(n.CreatedAtUtc));
    }

    public static MessageNotificationDto ToDto(MessageNotification n) => new(n.Id, n.ConversationId, n.Message, n.SenderId,
        n.ReceiverId, ApiFormats.Timestamp(n.CreatedAtUtc), n.IsRead, ApiFormats.Timestamp(n.CreatedAtUtc));

    public static GroupMessageNotificationDto ToDto(GroupMessageNotification n, string viewerId) => new(n.Id, n.ConversationId,
        n.Message, n.SenderId, n.GroupId, n.Recipients.Select(r => r.UserId).OrderBy(r => r, StringComparer.Ordinal).ToList(),
        ApiFormats.Timestamp(n.CreatedAtUtc), n.Recipients.FirstOrDefault(r => r.UserId == viewerId)?.IsRead ?? false,
        ApiFormats.Timestamp(n.CreatedAtUtc));
}
