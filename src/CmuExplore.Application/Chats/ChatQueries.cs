using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Formatting;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Chats;

public interface IChatQueries
{
    Task<IReadOnlyList<DirectConversationDto>> ListDirectAsync(DirectConversationFilter filter, CancellationToken cancellationToken);
    Task<DirectConversationDto> GetDirectAsync(string id, CancellationToken cancellationToken);
    Task<IReadOnlyList<GroupConversationDto>> ListGroupAsync(GroupConversationFilter filter, CancellationToken cancellationToken);
    Task<GroupConversationDto> GetGroupAsync(string id, CancellationToken cancellationToken);
}

/// <summary>
/// Only participants read a conversation (BACKEND_PLAN.md §8). A group chat can also be read by the group's members,
/// since the frontend adds members to the chat's participants lazily.
/// </summary>
public sealed class ChatQueries(IApplicationDbContext db, IViewerContext viewers) : IChatQueries
{
    public async Task<IReadOnlyList<DirectConversationDto>> ListDirectAsync(DirectConversationFilter filter, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = Direct().Where(c => c.Participants.Any(p => p.UserId == viewer.UserId));
        if (!string.IsNullOrWhiteSpace(filter.Participant))
            query = query.Where(c => c.Participants.Any(p => p.UserId == filter.Participant));
        var conversations = await query.OrderByDescending(c => c.UpdatedAtUtc).ThenBy(c => c.Id).ToListAsync(cancellationToken);
        return conversations.Select(ToDirectDto).ToList();
    }

    public async Task<DirectConversationDto> GetDirectAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var conversation = await Direct().Where(c => c.Participants.Any(p => p.UserId == viewer.UserId))
            .SingleOrDefaultAsync(c => c.Id == id, cancellationToken) ?? throw new NotFoundException("Conversation", id);
        return ToDirectDto(conversation);
    }

    public async Task<IReadOnlyList<GroupConversationDto>> ListGroupAsync(GroupConversationFilter filter, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = Readable(GroupChats(), viewer);
        if (!string.IsNullOrWhiteSpace(filter.Participant))
            query = query.Where(c => c.Participants.Any(p => p.UserId == filter.Participant));
        if (!string.IsNullOrWhiteSpace(filter.GroupId))
            query = query.Where(c => c.GroupId == filter.GroupId);
        var conversations = await query.OrderByDescending(c => c.UpdatedAtUtc).ThenBy(c => c.Id).ToListAsync(cancellationToken);
        return conversations.Select(ToGroupDto).ToList();
    }

    public async Task<GroupConversationDto> GetGroupAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var conversation = await Readable(GroupChats(), viewer).SingleOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException("Conversation", id);
        return ToGroupDto(conversation);
    }

    private IQueryable<Conversation> Direct() => db.Conversations.AsNoTracking()
        .Include(c => c.Participants).Include(c => c.Messages)
        .Where(c => c.Kind == ConversationKind.Direct);

    private IQueryable<Conversation> GroupChats() => db.Conversations.AsNoTracking()
        .Include(c => c.Participants).Include(c => c.Messages)
        .Where(c => c.Kind == ConversationKind.Group);

    private static IQueryable<Conversation> Readable(IQueryable<Conversation> query, Viewer viewer)
    {
        var (userId, groups) = (viewer.UserId, viewer.GroupIds.ToList());
        return query.Where(c => c.Participants.Any(p => p.UserId == userId) || (c.GroupId != null && groups.Contains(c.GroupId)));
    }

    private static DirectConversationDto ToDirectDto(Conversation c) => new(
        ConversationId: c.Id,
        SenderId: c.StartedById ?? "",
        Content: Content(c, receiverForGroup: null),
        Participants: c.Participants.Select(p => p.UserId).OrderBy(p => p == c.StartedById ? 0 : 1).ToList(),
        CreateAt: ApiFormats.Timestamp(c.UpdatedAtUtc),
        Timestamp: ApiFormats.Timestamp(c.UpdatedAtUtc));

    private static GroupConversationDto ToGroupDto(Conversation c) => new(
        ConversationId: c.Id,
        Content: Content(c, receiverForGroup: c.GroupId),
        Participants: c.Participants.Select(p => p.UserId).OrderBy(p => p, StringComparer.Ordinal).ToList(),
        CreateAt: ApiFormats.Timestamp(c.CreatedAtUtc),
        ReceiverId: c.GroupId ?? "",
        Timestamp: ApiFormats.Timestamp(c.UpdatedAtUtc));

    private static List<ChatContentDto> Content(Conversation c, string? receiverForGroup) =>
        c.Messages.OrderBy(m => m.Id).Select(m => new ChatContentDto(m.Text, m.Photos, m.Emoji, m.SenderId,
            receiverForGroup ?? m.ReceiverId ?? "", ApiFormats.Timestamp(m.CreatedAtUtc))).ToList();
}
