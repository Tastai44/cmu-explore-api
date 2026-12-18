using CmuExplore.Domain.Common;

namespace CmuExplore.Domain.Entities;

/// <summary>"New message" badge for a direct chat (the frontend's <c>IMessageNoti</c>): one per sender → receiver.</summary>
public class MessageNotification
{
    public string Id { get; private set; } = null!;
    public string ConversationId { get; private set; } = null!;
    public string SenderId { get; private set; } = null!;
    public string ReceiverId { get; private set; } = null!;
    public string Message { get; private set; } = "";
    public bool IsRead { get; private set; }
    /// <summary>Time of the latest message.</summary>
    public DateTime CreatedAtUtc { get; private set; }

    private MessageNotification() { } // EF Core

    public static MessageNotification Create(string id, string conversationId, string senderId, string receiverId,
        string message, DateTime atUtc) => new()
    {
        Id = Guard.Id(id, nameof(Id)),
        ConversationId = Guard.Id(conversationId, nameof(ConversationId)),
        SenderId = Guard.Id(senderId, nameof(SenderId)),
        ReceiverId = Guard.Id(receiverId, nameof(ReceiverId)),
        Message = Guard.Text(message, nameof(Message), Limits.LongText),
        CreatedAtUtc = Guard.Utc(atUtc),
    };

    /// <summary>A newer message from the same sender: show it and mark it unread again.</summary>
    public void Refresh(string message, DateTime atUtc)
    {
        Message = Guard.Text(message, nameof(Message), Limits.LongText);
        CreatedAtUtc = Guard.Utc(atUtc);
        IsRead = false;
    }

    public void SetRead(bool isRead) => IsRead = isRead;
}

/// <summary>"New message" badge for a group chat (the frontend's <c>IGroupMessageNoti</c>): one per sender → group,
/// with read state per recipient.</summary>
public class GroupMessageNotification
{
    public string Id { get; private set; } = null!;
    public string ConversationId { get; private set; } = null!;
    public string GroupId { get; private set; } = null!;
    public string SenderId { get; private set; } = null!;
    public string Message { get; private set; } = "";
    public DateTime CreatedAtUtc { get; private set; }

    private readonly List<GroupMessageNotificationRecipient> _recipients = [];
    public IReadOnlyCollection<GroupMessageNotificationRecipient> Recipients => _recipients;

    private GroupMessageNotification() { } // EF Core

    public static GroupMessageNotification Create(string id, string conversationId, string groupId, string senderId,
        IEnumerable<string> recipientIds, string message, DateTime atUtc)
    {
        var notification = new GroupMessageNotification
        {
            Id = Guard.Id(id, nameof(Id)),
            ConversationId = Guard.Id(conversationId, nameof(ConversationId)),
            GroupId = Guard.Id(groupId, nameof(GroupId)),
            SenderId = Guard.Id(senderId, nameof(SenderId)),
        };
        notification.Refresh(recipientIds, message, atUtc);
        return notification;
    }

    /// <summary>A newer message: replace the recipients (the group's members) and mark it unread for all of them.</summary>
    public void Refresh(IEnumerable<string> recipientIds, string message, DateTime atUtc)
    {
        Message = Guard.Text(message, nameof(Message), Limits.LongText);
        CreatedAtUtc = Guard.Utc(atUtc);
        var wanted = recipientIds.ToHashSet();
        _recipients.RemoveAll(r => !wanted.Contains(r.UserId));
        foreach (var recipient in _recipients)
            recipient.IsRead = false;
        foreach (var userId in wanted.Where(u => _recipients.All(r => r.UserId != u)))
            _recipients.Add(new GroupMessageNotificationRecipient(Id, Guard.Id(userId, "Recipient id")));
    }

    public bool MarkRead(string userId, bool isRead = true)
    {
        var recipient = _recipients.FirstOrDefault(r => r.UserId == userId);
        if (recipient is null)
            return false;
        recipient.IsRead = isRead;
        return true;
    }
}

public class GroupMessageNotificationRecipient(string notificationId, string userId)
{
    public string NotificationId { get; private set; } = notificationId;
    public string UserId { get; private set; } = userId;
    public bool IsRead { get; internal set; }
}
