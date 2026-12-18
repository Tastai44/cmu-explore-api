namespace CmuExplore.Domain.Enums;

/// <summary>Stored as "direct" / "group".</summary>
public enum ConversationKind
{
    /// <summary>Between two users (the frontend's <c>Message</c>).</summary>
    Direct,
    /// <summary>A group's chat (the frontend's <c>GroupMessage</c>); one per group.</summary>
    Group,
}
