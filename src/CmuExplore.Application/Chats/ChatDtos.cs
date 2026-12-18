namespace CmuExplore.Application.Chats;

/// <summary>One message (the frontend's <c>Conversation</c>, an entry of <c>content[]</c>).</summary>
public sealed record ChatContentDto(string Message, IReadOnlyList<string> PhotoMessage, string Emoji, string SenderId,
    // The other user in a direct chat; the group id in a group chat.
    string ReceiverId,
    string CreatedAt);

/// <summary>A direct conversation (the frontend's <c>Message</c>).</summary>
public sealed record DirectConversationDto(
    string ConversationId,
    // Who sent the first message.
    string SenderId,
    IReadOnlyList<ChatContentDto> Content,
    IReadOnlyList<string> Participants,
    // Time of the last message, as the browser store updated it on every send.
    string CreateAt,
    string Timestamp);

/// <summary>A group's chat (the frontend's <c>GroupMessage</c>).</summary>
public sealed record GroupConversationDto(
    string ConversationId,
    IReadOnlyList<ChatContentDto> Content,
    IReadOnlyList<string> Participants,
    string CreateAt,
    // The group id.
    string ReceiverId,
    string Timestamp);

public sealed record DirectConversationFilter
{
    public string? Participant { get; init; }
}

public sealed record GroupConversationFilter
{
    public string? Participant { get; init; }
    public string? GroupId { get; init; }
}
