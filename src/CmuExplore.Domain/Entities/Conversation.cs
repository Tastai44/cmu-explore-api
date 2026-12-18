using CmuExplore.Domain.Common;
using CmuExplore.Domain.Enums;

namespace CmuExplore.Domain.Entities;

/// <summary>
/// A chat: either between two users (the frontend's <c>Message</c>) or a group's chat (<c>GroupMessage</c>, one per
/// group, deleted with the group). Its messages are the frontend's <c>content[]</c>.
/// </summary>
public class Conversation
{
    public string Id { get; private set; } = null!;
    public ConversationKind Kind { get; private set; }
    public string? GroupId { get; private set; }
    /// <summary>Who sent the first message of a direct conversation (the frontend's <c>Message.senderId</c>).</summary>
    public string? StartedById { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    /// <summary>Time of the last message.</summary>
    public DateTime UpdatedAtUtc { get; private set; }

    private readonly List<ConversationParticipant> _participants = [];
    public IReadOnlyCollection<ConversationParticipant> Participants => _participants;
    private readonly List<ChatMessage> _messages = [];
    public IReadOnlyCollection<ChatMessage> Messages => _messages;

    private Conversation() { } // EF Core

    public static Conversation StartDirect(string id, string senderId, string receiverId, DateTime atUtc)
    {
        if (senderId == receiverId)
            throw new DomainException("A direct conversation needs two different users.");
        var conversation = New(id, ConversationKind.Direct, atUtc);
        conversation.StartedById = Guard.Id(senderId, nameof(StartedById));
        conversation.AddParticipants([senderId, receiverId]);
        return conversation;
    }

    public static Conversation StartGroup(string id, string groupId, IEnumerable<string> participantIds, DateTime atUtc)
    {
        var conversation = New(id, ConversationKind.Group, atUtc);
        conversation.GroupId = Guard.Id(groupId, nameof(GroupId));
        conversation.AddParticipants(participantIds);
        return conversation;
    }

    private static Conversation New(string id, ConversationKind kind, DateTime atUtc) => new()
    {
        Id = Guard.Id(id, nameof(Id)),
        Kind = kind,
        CreatedAtUtc = Guard.Utc(atUtc),
        UpdatedAtUtc = Guard.Utc(atUtc),
    };

    public bool IsParticipant(string userId) => _participants.Any(p => p.UserId == userId);

    public void AddParticipants(IEnumerable<string> userIds)
    {
        foreach (var userId in userIds.Distinct())
        {
            if (!IsParticipant(userId))
                _participants.Add(new ConversationParticipant(Id, Guard.Id(userId, nameof(ConversationParticipant.UserId))));
        }
    }

    /// <summary>
    /// Appends a message. <paramref name="receiverId"/> is the other user in a direct conversation and null in a group
    /// chat (the frontend sends the group id there; the DTO puts it back).
    /// </summary>
    public ChatMessage AddMessage(string senderId, string? receiverId, string text, string? emoji,
        IEnumerable<string>? photos, DateTime atUtc)
    {
        var message = new ChatMessage(Id, Guard.Id(senderId, nameof(ChatMessage.SenderId)),
            Kind == ConversationKind.Direct ? Guard.Id(receiverId, nameof(ChatMessage.ReceiverId)) : null,
            Guard.Text(text, nameof(ChatMessage.Text), Limits.LongText), Guard.Text(emoji, nameof(ChatMessage.Emoji), Limits.Emoji),
            Guard.FileNames(photos, nameof(ChatMessage.Photos)), Guard.Utc(atUtc));
        _messages.Add(message);
        UpdatedAtUtc = message.CreatedAtUtc;
        return message;
    }
}

public class ConversationParticipant(string conversationId, string userId)
{
    public string ConversationId { get; private set; } = conversationId;
    public string UserId { get; private set; } = userId;
}

/// <summary>One entry of a conversation's <c>content[]</c>. The database id keeps them in order.</summary>
public class ChatMessage(string conversationId, string senderId, string? receiverId, string text, string emoji,
    string[] photos, DateTime createdAtUtc)
{
    public long Id { get; private set; }
    public string ConversationId { get; private set; } = conversationId;
    public string SenderId { get; private set; } = senderId;
    public string? ReceiverId { get; private set; } = receiverId;
    public string Text { get; private set; } = text;
    public string Emoji { get; private set; } = emoji;
    public string[] Photos { get; private set; } = photos;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}
