using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Application.Events;
using CmuExplore.Application.Posts;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Notifications;

/// <summary>
/// <c>POST /api/notifications</c>. <c>actionBy</c> is always the caller. <c>receiverId</c>: who to notify (ids that
/// aren't users, such as a group id from a share to a group, are skipped). <c>sourceId</c>: the comment or share that
/// caused it; when left out the server links the caller's newest unlinked comment ("commented …") or share ("shared …").
/// </summary>
public sealed record CreateNotificationRequest(
    string? NotiId,
    string? ContentId,
    string? ActionMessage,
    string? ActionTo,
    IReadOnlyList<string>? ReceiverId,
    string? Status,
    string? SourceId);

public sealed record MarkReadRequest(bool? IsRead);

/// <summary><c>PUT /api/message-notifications</c>: one badge per sender → receiver pair. The sender is the caller.</summary>
public sealed record UpsertMessageNotificationRequest(string? ConversationId, string? ReceiverId, string? Message);

/// <summary><c>PUT /api/group-message-notifications</c>: one badge per sender → group pair. The sender is the caller.</summary>
public sealed record UpsertGroupMessageNotificationRequest(string? ConversationId, string? GroupId, IReadOnlyList<string>? Members,
    string? Message);

public interface INotificationCommands
{
    Task<NotificationDto> CreateAsync(CreateNotificationRequest request, CancellationToken cancellationToken);
    Task<NotificationDto> MarkReadAsync(string id, MarkReadRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(string id, CancellationToken cancellationToken);
    Task DeleteByContentAsync(string contentId, CancellationToken cancellationToken);
    Task<MessageNotificationDto> UpsertMessageAsync(UpsertMessageNotificationRequest request, CancellationToken cancellationToken);
    Task<MessageNotificationDto> MarkMessageReadAsync(string id, MarkReadRequest request, CancellationToken cancellationToken);
    Task<GroupMessageNotificationDto> UpsertGroupMessageAsync(UpsertGroupMessageNotificationRequest request, CancellationToken cancellationToken);
    Task<GroupMessageNotificationDto> MarkGroupMessageReadAsync(string id, MarkReadRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// You only read and mark notifications sent to you, and <c>actionBy</c> is always the caller (BACKEND_PLAN.md §8).
/// Only the person who acted (or an admin) deletes a notification.
/// </summary>
public sealed class NotificationCommands(IApplicationDbContext db, IViewerContext viewers, TimeProvider clock) : INotificationCommands
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<NotificationDto> CreateAsync(CreateNotificationRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        viewer.RequireProfile();
        var contentId = Inputs.Required(request.ContentId, "contentId");
        var message = Inputs.Required(request.ActionMessage, "actionMessage");
        var isPost = await db.Posts.Where(PostQueries.VisibleTo(viewer, db)).AnyAsync(p => p.Id == contentId, cancellationToken);
        if (!isPost && !await db.Events.Where(EventQueries.VisibleTo(viewer)).AnyAsync(e => e.Id == contentId, cancellationToken))
            throw new NotFoundException("Post or event", contentId);

        var wanted = (request.ReceiverId ?? []).Distinct().ToList();
        var recipients = await db.Users.Where(u => wanted.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
        var sourceId = string.IsNullOrWhiteSpace(request.SourceId)
            ? await GuessSourceAsync(contentId, isPost, viewer.UserId, message, cancellationToken)
            : request.SourceId;

        var details = new NotificationDetails(message, viewer.UserId, string.IsNullOrWhiteSpace(request.ActionTo) ? null : request.ActionTo,
            request.Status ?? "", recipients, sourceId);
        var id = Inputs.IdOrNew(request.NotiId);
        var notification = isPost ? Notification.ForPost(id, contentId, details, Now) : Notification.ForEvent(id, contentId, details, Now);
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(cancellationToken);
        return NotificationQueries.ToDto(notification, viewer.UserId);
    }

    public async Task<NotificationDto> MarkReadAsync(string id, MarkReadRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var notification = await db.Notifications.Include(n => n.Recipients).SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (notification is null || (notification.ActionById != viewer.UserId && notification.Recipients.All(r => r.UserId != viewer.UserId)))
            throw new NotFoundException("Notification", id);
        if (!notification.MarkRead(viewer.UserId, request.IsRead ?? true))
            throw new ForbiddenException("Only a recipient can mark a notification read.");
        await db.SaveChangesAsync(cancellationToken);
        return NotificationQueries.ToDto(notification, viewer.UserId);
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var notification = await db.Notifications.Include(n => n.Recipients).SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (notification is null ||
            (!viewer.IsAdmin && notification.ActionById != viewer.UserId && notification.Recipients.All(r => r.UserId != viewer.UserId)))
            throw new NotFoundException("Notification", id);
        if (notification.ActionById != viewer.UserId && !viewer.IsAdmin)
            throw new ForbiddenException("Only the person who acted can delete a notification.");
        db.Notifications.Remove(notification);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// <c>DELETE /api/notifications?contentId=</c>: the content's owner or an admin removes all its notifications;
    /// anyone else removes only the ones they caused.
    /// </summary>
    public async Task DeleteByContentAsync(string contentId, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var ownsContent = viewer.IsAdmin ||
                          await db.Posts.AnyAsync(p => p.Id == contentId && p.OwnerId == viewer.UserId, cancellationToken) ||
                          await db.Events.AnyAsync(e => e.Id == contentId && e.OwnerId == viewer.UserId, cancellationToken);
        var notifications = await db.Notifications
            .Where(n => n.PostId == contentId || n.EventId == contentId)
            .Where(n => ownsContent || n.ActionById == viewer.UserId)
            .ToListAsync(cancellationToken);
        db.Notifications.RemoveRange(notifications);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The caller must be in the conversation, and the receiver too.</summary>
    public async Task<MessageNotificationDto> UpsertMessageAsync(UpsertMessageNotificationRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var conversationId = Inputs.Required(request.ConversationId, "conversationId");
        var receiverId = Inputs.Required(request.ReceiverId, "receiverId");
        var conversation = await db.Conversations.AsNoTracking().Include(c => c.Participants)
            .SingleOrDefaultAsync(c => c.Id == conversationId && c.Kind == ConversationKind.Direct, cancellationToken);
        if (conversation is null || !conversation.IsParticipant(viewer.UserId))
            throw new NotFoundException("Conversation", conversationId);
        if (!conversation.IsParticipant(receiverId) || receiverId == viewer.UserId)
            throw QueryValidation.Invalid("receiverId", "The receiver must be the other person in the conversation.");

        var badge = await db.MessageNotifications.SingleOrDefaultAsync(n => n.SenderId == viewer.UserId && n.ReceiverId == receiverId,
            cancellationToken);
        if (badge is null)
        {
            badge = MessageNotification.Create(Domain.Common.EntityId.New(), conversationId, viewer.UserId, receiverId, request.Message ?? "", Now);
            db.MessageNotifications.Add(badge);
        }
        else
        {
            badge.Refresh(request.Message ?? "", Now);
        }

        await db.SaveChangesAsync(cancellationToken);
        return NotificationQueries.ToDto(badge);
    }

    public async Task<MessageNotificationDto> MarkMessageReadAsync(string id, MarkReadRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var badge = await db.MessageNotifications.SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (badge is null || (badge.ReceiverId != viewer.UserId && badge.SenderId != viewer.UserId))
            throw new NotFoundException("Message notification", id);
        if (badge.ReceiverId != viewer.UserId)
            throw new ForbiddenException("Only the receiver can mark a message read.");
        badge.SetRead(request.IsRead ?? true);
        await db.SaveChangesAsync(cancellationToken);
        return NotificationQueries.ToDto(badge);
    }

    /// <summary>The caller must be a group member; badges go to the listed people who are members too.</summary>
    public async Task<GroupMessageNotificationDto> UpsertGroupMessageAsync(UpsertGroupMessageNotificationRequest request,
        CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var groupId = Inputs.Required(request.GroupId, "groupId");
        var conversationId = Inputs.Required(request.ConversationId, "conversationId");
        var group = await db.Groups.AsNoTracking().Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == groupId, cancellationToken)
            ?? throw new NotFoundException("Group", groupId);
        if (!group.IsMember(viewer.UserId))
            throw new ForbiddenException("Only group members can notify the group.");
        if (!await db.Conversations.AnyAsync(c => c.Id == conversationId && c.GroupId == groupId, cancellationToken))
            throw QueryValidation.Invalid("conversationId", "That is not this group's chat.");

        var recipients = (request.Members ?? []).Where(group.IsMember).Where(m => m != viewer.UserId).Distinct().ToList();
        var badge = await db.GroupMessageNotifications.Include(n => n.Recipients)
            .SingleOrDefaultAsync(n => n.SenderId == viewer.UserId && n.GroupId == groupId, cancellationToken);
        if (badge is null)
        {
            badge = GroupMessageNotification.Create(Domain.Common.EntityId.New(), conversationId, groupId, viewer.UserId, recipients,
                request.Message ?? "", Now);
            db.GroupMessageNotifications.Add(badge);
        }
        else
        {
            badge.Refresh(recipients, request.Message ?? "", Now);
        }

        await db.SaveChangesAsync(cancellationToken);
        return NotificationQueries.ToDto(badge, viewer.UserId);
    }

    public async Task<GroupMessageNotificationDto> MarkGroupMessageReadAsync(string id, MarkReadRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var badge = await db.GroupMessageNotifications.Include(n => n.Recipients).SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (badge is null || (badge.SenderId != viewer.UserId && badge.Recipients.All(r => r.UserId != viewer.UserId)))
            throw new NotFoundException("Group message notification", id);
        if (!badge.MarkRead(viewer.UserId, request.IsRead ?? true))
            throw new ForbiddenException("Only a recipient can mark a message read.");
        await db.SaveChangesAsync(cancellationToken);
        return NotificationQueries.ToDto(badge, viewer.UserId);
    }

    /// <summary>The caller's newest comment or share on the content that no notification points at yet.</summary>
    private async Task<string?> GuessSourceAsync(string contentId, bool isPost, string actorId, string message, CancellationToken cancellationToken)
    {
        var verb = message.TrimStart();
        var linked = db.Notifications.Where(n => n.SourceId != null).Select(n => n.SourceId!);
        if (isPost && verb.StartsWith("commented", StringComparison.OrdinalIgnoreCase))
            return await db.PostComments.Where(c => c.PostId == contentId && c.AuthorId == actorId && !linked.Contains(c.Id))
                .OrderByDescending(c => c.CreatedAtUtc).Select(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (!verb.StartsWith("shared", StringComparison.OrdinalIgnoreCase))
            return null;
        return isPost
            ? await db.Posts.Where(p => p.Id == contentId).SelectMany(p => p.Shares)
                .Where(s => s.ShareBy == actorId && !linked.Contains(s.Id))
                .OrderByDescending(s => s.CreatedAtUtc).Select(s => s.Id).FirstOrDefaultAsync(cancellationToken)
            : await db.Events.Where(e => e.Id == contentId).SelectMany(e => e.Shares)
                .Where(s => s.ShareBy == actorId && !linked.Contains(s.Id))
                .OrderByDescending(s => s.CreatedAtUtc).Select(s => s.Id).FirstOrDefaultAsync(cancellationToken);
    }
}
