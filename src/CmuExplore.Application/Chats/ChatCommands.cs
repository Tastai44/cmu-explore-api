using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Chats;

/// <summary>A message's content (the frontend's <c>Conversation</c>); its sender, receiver and time come from the server.</summary>
public sealed record ChatContentInput(string? Message, IReadOnlyList<string>? PhotoMessage, string? Emoji);

/// <summary><c>POST /api/conversations/direct/messages</c>. The sender is the caller.</summary>
public sealed record SendDirectMessageRequest(string? ReceiverId, ChatContentInput? Content);

/// <summary><c>POST /api/groups/{id}/messages</c>. <c>participants</c> are added to the chat if they are group members.</summary>
public sealed record SendGroupMessageRequest(IReadOnlyList<string>? Participants, ChatContentInput? Content);

public sealed record AddChatParticipantsRequest(IReadOnlyList<string>? Uids);

public sealed record SentMessageResult(string ConversationId);

public interface IChatCommands
{
    Task<SentMessageResult> SendDirectAsync(SendDirectMessageRequest request, CancellationToken cancellationToken);
    Task<SentMessageResult> SendGroupAsync(string groupId, SendGroupMessageRequest request, CancellationToken cancellationToken);
    Task AddGroupParticipantsAsync(string groupId, AddChatParticipantsRequest request, CancellationToken cancellationToken);
}

/// <summary>Only participants send in a conversation (BACKEND_PLAN.md §8); in a group chat, only group members.</summary>
public sealed class ChatCommands(IApplicationDbContext db, IViewerContext viewers, TimeProvider clock) : IChatCommands
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Appends to the caller's conversation with the receiver, starting it if there is none.</summary>
    public async Task<SentMessageResult> SendDirectAsync(SendDirectMessageRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        viewer.RequireProfile();
        var receiverId = Inputs.Required(request.ReceiverId, "receiverId");
        if (receiverId == viewer.UserId)
            throw QueryValidation.Invalid("receiverId", "You can't message yourself.");
        if (!await db.Users.AnyAsync(u => u.Id == receiverId, cancellationToken))
            throw new NotFoundException("User", receiverId);

        var conversation = await db.Conversations.Include(c => c.Participants)
            .Where(c => c.Kind == ConversationKind.Direct)
            .Where(c => c.Participants.Any(p => p.UserId == viewer.UserId) && c.Participants.Any(p => p.UserId == receiverId))
            .OrderBy(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (conversation is null)
        {
            conversation = Conversation.StartDirect(EntityId.New(), viewer.UserId, receiverId, Now);
            db.Conversations.Add(conversation);
        }

        var content = Content(request.Content);
        conversation.AddMessage(viewer.UserId, receiverId, content.Message ?? "", content.Emoji, content.PhotoMessage, Now);
        await db.SaveChangesAsync(cancellationToken);
        return new SentMessageResult(conversation.Id);
    }

    public async Task<SentMessageResult> SendGroupAsync(string groupId, SendGroupMessageRequest request, CancellationToken cancellationToken)
    {
        var (group, viewer) = await LoadGroupAsync(groupId, cancellationToken);
        if (!group.IsMember(viewer.UserId))
            throw new ForbiddenException("Only group members can write in the group chat.");

        var conversation = await GroupChatAsync(groupId, cancellationToken);
        var participants = (request.Participants ?? []).Where(group.IsMember).Append(viewer.UserId).ToList();
        if (conversation is null)
        {
            conversation = Conversation.StartGroup(EntityId.New(), groupId, participants, Now);
            db.Conversations.Add(conversation);
        }
        else
        {
            conversation.AddParticipants(participants);
        }

        var content = Content(request.Content);
        conversation.AddMessage(viewer.UserId, null, content.Message ?? "", content.Emoji, content.PhotoMessage, Now);
        await db.SaveChangesAsync(cancellationToken);
        return new SentMessageResult(conversation.Id);
    }

    /// <summary>
    /// The host adds people to the group chat (the frontend does this just before adding them as members). A no-op
    /// when the group has no chat yet, as in the frontend.
    /// </summary>
    public async Task AddGroupParticipantsAsync(string groupId, AddChatParticipantsRequest request, CancellationToken cancellationToken)
    {
        var (group, viewer) = await LoadGroupAsync(groupId, cancellationToken);
        if (group.HostId != viewer.UserId)
            throw new ForbiddenException("Only the group's host can add people to its chat.");
        var conversation = await GroupChatAsync(groupId, cancellationToken);
        if (conversation is null)
            return;

        var wanted = (request.Uids ?? []).Distinct().ToList();
        var known = await db.Users.Where(u => wanted.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
        if (known.Count != wanted.Count)
            throw QueryValidation.Invalid("uids", $"Unknown users: {string.Join(", ", wanted.Except(known))}.");
        conversation.AddParticipants(known);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Group Group, Viewer Viewer)> LoadGroupAsync(string groupId, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var group = await db.Groups.AsNoTracking().Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == groupId, cancellationToken)
            ?? throw new NotFoundException("Group", groupId);
        return (group, viewer);
    }

    private Task<Conversation?> GroupChatAsync(string groupId, CancellationToken cancellationToken) =>
        db.Conversations.Include(c => c.Participants).SingleOrDefaultAsync(c => c.GroupId == groupId, cancellationToken);

    private static ChatContentInput Content(ChatContentInput? content)
    {
        if (content is null || (string.IsNullOrWhiteSpace(content.Message) && (content.PhotoMessage?.Count ?? 0) == 0 &&
                                string.IsNullOrWhiteSpace(content.Emoji)))
            throw QueryValidation.Invalid("content", "A message needs text, a photo or an emoji.");
        return content;
    }
}
