using CmuExplore.Domain.Common;

namespace CmuExplore.Domain.Entities;

/// <summary>
/// An activity notification (the frontend's <c>INoti</c>) about a post or an event: exactly one of
/// <see cref="PostId"/> and <see cref="EventId"/> is set, so deleting the content deletes its notifications.
/// Read state is per recipient.
/// </summary>
public class Notification
{
    public string Id { get; private set; } = null!;
    public string? PostId { get; private set; }
    public string? EventId { get; private set; }
    public string ActionMessage { get; private set; } = "";
    public string ActionById { get; private set; } = null!;
    /// <summary>Who the action was aimed at: a user id or, for a share to a group, a group id. Not a foreign key.</summary>
    public string? ActionTo { get; private set; }
    /// <summary>A copy of the content's visibility when the notification was made (e.g. "Public", "Private").</summary>
    public string Status { get; private set; } = "";
    /// <summary>The comment or share that caused it, so undoing that action removes exactly this notification.</summary>
    public string? SourceId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    private readonly List<NotificationRecipient> _recipients = [];
    public IReadOnlyCollection<NotificationRecipient> Recipients => _recipients;

    /// <summary>The frontend's <c>contentId</c>.</summary>
    public string ContentId => PostId ?? EventId!;

    private Notification() { } // EF Core

    public static Notification ForPost(string id, string postId, NotificationDetails details, DateTime atUtc) =>
        Create(id, details, atUtc, postId: Guard.Id(postId, nameof(PostId)));

    public static Notification ForEvent(string id, string eventId, NotificationDetails details, DateTime atUtc) =>
        Create(id, details, atUtc, eventId: Guard.Id(eventId, nameof(EventId)));

    private static Notification Create(string id, NotificationDetails d, DateTime atUtc, string? postId = null,
        string? eventId = null)
    {
        var notification = new Notification
        {
            Id = Guard.Id(id, nameof(Id)),
            PostId = postId,
            EventId = eventId,
            ActionMessage = Guard.Text(d.ActionMessage, nameof(ActionMessage), Limits.LongText),
            ActionById = Guard.Id(d.ActionById, nameof(ActionById)),
            ActionTo = Guard.OptionalId(d.ActionTo, nameof(ActionTo)),
            Status = Guard.Text(d.Status, nameof(Status), Limits.Status),
            SourceId = Guard.OptionalId(d.SourceId, nameof(SourceId)),
            CreatedAtUtc = Guard.Utc(atUtc),
        };
        foreach (var userId in d.RecipientIds.Distinct().Where(r => r != notification.ActionById))
            notification._recipients.Add(new NotificationRecipient(notification.Id, Guard.Id(userId, "Recipient id")));
        return notification;
    }

    /// <summary>Marks it read for one recipient. False if they aren't a recipient.</summary>
    public bool MarkRead(string userId, bool isRead = true)
    {
        var recipient = _recipients.FirstOrDefault(r => r.UserId == userId);
        if (recipient is null)
            return false;
        recipient.IsRead = isRead;
        return true;
    }
}

public sealed record NotificationDetails(
    string ActionMessage,
    string ActionById,
    string? ActionTo,
    string Status,
    IEnumerable<string> RecipientIds,
    string? SourceId = null);

public class NotificationRecipient(string notificationId, string userId)
{
    public string NotificationId { get; private set; } = notificationId;
    public string UserId { get; private set; } = userId;
    public bool IsRead { get; internal set; }
}
