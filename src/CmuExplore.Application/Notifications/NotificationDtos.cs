namespace CmuExplore.Application.Notifications;

/// <summary>The frontend's <c>INoti</c> (src/interface/Notification.tsx).</summary>
public sealed record NotificationDto(
    string NotiId,
    string ContentId,
    string ActionMessage,
    string ActionBy,
    string? ActionTo,
    // Every recipient for the person who acted; just the caller for a recipient.
    IReadOnlyList<string> ReceiverId,
    // The caller's own read state.
    bool IsRead,
    string Status,
    string DateCreated,
    string CreateAt);

/// <summary>The frontend's <c>IMessageNoti</c>.</summary>
public sealed record MessageNotificationDto(
    string NotiId,
    string ConversationId,
    string Message,
    string SenderId,
    string ReceiverId,
    string DateCreated,
    bool IsRead,
    string CreateAt);

/// <summary>The frontend's <c>IGroupMessageNoti</c>.</summary>
public sealed record GroupMessageNotificationDto(
    string NotiId,
    string ConversationId,
    string Message,
    string SenderId,
    string GroupId,
    IReadOnlyList<string> ReceiverId,
    string DateCreated,
    // The caller's own read state.
    bool IsRead,
    string CreateAt);

public sealed record NotificationFilter
{
    public string? ReceiverId { get; init; }
    public string? ContentId { get; init; }
}

public sealed record MessageNotificationFilter
{
    public string? ReceiverId { get; init; }
}

public sealed record GroupMessageNotificationFilter
{
    public string? ReceiverId { get; init; }
    public string? GroupId { get; init; }
}
