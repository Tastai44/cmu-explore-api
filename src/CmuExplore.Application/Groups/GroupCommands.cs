using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Groups;

/// <summary><c>POST /api/groups</c>. The host is the caller and always a member.</summary>
public sealed record CreateGroupRequest(string? GId, string? GroupName, string? Status, string? Details, string? CoverPhoto,
    IReadOnlyList<string>? Members);

/// <summary>
/// <c>PATCH /api/groups/{id}</c>, host only. <c>members</c> replaces the member list (as <c>api.ts</c> documents);
/// the host stays a member whatever is sent. <c>hostId</c> can't be changed.
/// </summary>
public sealed record UpdateGroupRequest(string? GroupName, string? Status, string? Details, string? CoverPhoto,
    IReadOnlyList<string>? Members);

public sealed record AddMembersRequest(IReadOnlyList<string>? Uids);

public interface IGroupCommands
{
    Task<GroupDto> CreateAsync(CreateGroupRequest request, CancellationToken cancellationToken);
    Task<GroupDto> UpdateAsync(string id, UpdateGroupRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(string id, CancellationToken cancellationToken);
    Task AddMembersAsync(string id, AddMembersRequest request, CancellationToken cancellationToken);
    Task RemoveMemberAsync(string id, string userId, CancellationToken cancellationToken);
}

/// <summary>
/// Group writes (BACKEND_PLAN.md §8): only the host edits the group, adds or removes members, and deletes it; a member
/// may also leave. The host can never be removed (a no-op, as in the frontend).
/// </summary>
public sealed class GroupCommands(IApplicationDbContext db, IViewerContext viewers, TimeProvider clock) : IGroupCommands
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<GroupDto> CreateAsync(CreateGroupRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        viewer.RequireProfile();
        var members = await ExistingUsersAsync(request.Members, cancellationToken);
        var group = Group.Create(Inputs.IdOrNew(request.GId), Inputs.Required(request.GroupName, "groupName"), viewer.UserId,
            Inputs.Enum<GroupPrivacy>(request.Status, "status"), request.Details ?? "", request.CoverPhoto ?? "", Now, members);
        db.Groups.Add(group);
        await db.SaveChangesAsync(cancellationToken);
        return group.ToDto();
    }

    public async Task<GroupDto> UpdateAsync(string id, UpdateGroupRequest request, CancellationToken cancellationToken)
    {
        var group = await LoadAsHostAsync(id, cancellationToken);
        group.Update(request.GroupName ?? group.Name,
            request.Status is null ? group.Status : Inputs.Enum<GroupPrivacy>(request.Status, "status"),
            request.Details ?? group.Details, request.CoverPhoto ?? group.CoverPhoto, Now);
        if (request.Members is not null)
            group.SetMembers(await ExistingUsersAsync(request.Members, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
        return group.ToDto();
    }

    /// <summary>The database removes its members, posts (and their notifications), group chat and chat badges.</summary>
    public async Task DeleteAsync(string id, CancellationToken cancellationToken)
    {
        var group = await LoadAsHostAsync(id, cancellationToken);
        db.Groups.Remove(group);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddMembersAsync(string id, AddMembersRequest request, CancellationToken cancellationToken)
    {
        var group = await LoadAsHostAsync(id, cancellationToken);
        group.AddMembers(await ExistingUsersAsync(request.Uids, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveMemberAsync(string id, string userId, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var group = await db.Groups.Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw new NotFoundException("Group", id);
        if (group.HostId != viewer.UserId && userId != viewer.UserId)
            throw new ForbiddenException("Only the host can remove other members.");
        if (group.RemoveMember(userId))
            await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Group> LoadAsHostAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var group = await db.Groups.Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == id, cancellationToken)
            ?? throw new NotFoundException("Group", id);
        return group.HostId == viewer.UserId ? group : throw new ForbiddenException("Only the group's host can do this.");
    }

    /// <summary>Member ids must be existing users (400 naming the unknown ones).</summary>
    private async Task<IReadOnlyList<string>> ExistingUsersAsync(IReadOnlyList<string>? ids, CancellationToken cancellationToken)
    {
        var wanted = (ids ?? []).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();
        if (wanted.Count == 0)
            return wanted;
        var found = await db.Users.Where(u => wanted.Contains(u.Id)).Select(u => u.Id).ToListAsync(cancellationToken);
        var unknown = wanted.Except(found).ToList();
        return unknown.Count == 0
            ? wanted
            : throw QueryValidation.Invalid("members", $"Unknown users: {string.Join(", ", unknown)}.");
    }
}
