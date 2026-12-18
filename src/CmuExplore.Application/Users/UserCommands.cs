using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Application.Posts;
using CmuExplore.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Users;

/// <summary>
/// <c>PATCH /api/users/{id}</c>: the fields you may edit on your own profile. <c>uid</c>, <c>email</c>,
/// <c>userRole</c>, <c>friendList</c> and <c>savedPosts</c> are never taken from the body.
/// </summary>
public sealed record UpdateProfileRequest(
    string? Username,
    string? FirstName,
    string? LastName,
    string? AboutMe,
    string? Faculty,
    string? Instagram,
    string? Year,
    string? ProfilePhoto,
    string? CoverPhoto,
    bool? IsActive);

public sealed record AddFriendRequest(string? FriendId);

public interface IUserCommands
{
    Task<UserDto> UpdateAsync(string id, UpdateProfileRequest request, CancellationToken cancellationToken);
    Task AddFriendAsync(string id, AddFriendRequest request, CancellationToken cancellationToken);
    Task RemoveFriendAsync(string id, string friendId, CancellationToken cancellationToken);
    Task SavePostAsync(string id, string postId, CancellationToken cancellationToken);
    Task UnsavePostAsync(string id, string postId, CancellationToken cancellationToken);
}

/// <summary>You change only your own profile, friends and saved posts (BACKEND_PLAN.md §8).</summary>
public sealed class UserCommands(IApplicationDbContext db, IViewerContext viewers, TimeProvider clock) : IUserCommands
{
    public async Task<UserDto> UpdateAsync(string id, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var (user, viewer) = await LoadSelfAsync(id, cancellationToken);
        user.UpdateProfile(request.Username ?? user.Username, request.FirstName ?? user.FirstName, request.LastName ?? user.LastName,
            request.Faculty ?? user.Faculty, request.Year ?? user.Year, request.AboutMe ?? user.AboutMe, request.Instagram ?? user.Instagram);
        if (request.ProfilePhoto is not null || request.CoverPhoto is not null)
            user.SetPhotos(request.ProfilePhoto ?? user.ProfilePhoto, request.CoverPhoto ?? user.CoverPhoto);
        if (request.IsActive is { } active)
            user.SetActive(active);
        await db.SaveChangesAsync(cancellationToken);
        return user.ToDto(viewer.UserId, viewer.IsAdmin);
    }

    /// <summary>Adds the friendship on both sides, as the frontend does.</summary>
    public async Task AddFriendAsync(string id, AddFriendRequest request, CancellationToken cancellationToken)
    {
        var (user, _) = await LoadSelfAsync(id, cancellationToken);
        var friendId = Inputs.Required(request.FriendId, "friendId");
        var friend = await db.Users.Include(u => u.Friendships).SingleOrDefaultAsync(u => u.Id == friendId, cancellationToken)
            ?? throw new NotFoundException("User", friendId);
        var now = clock.GetUtcNow().UtcDateTime;
        var added = user.AddFriend(friend.Id, now) | friend.AddFriend(user.Id, now);
        if (added)
            await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveFriendAsync(string id, string friendId, CancellationToken cancellationToken)
    {
        var (user, _) = await LoadSelfAsync(id, cancellationToken);
        var friend = await db.Users.Include(u => u.Friendships).SingleOrDefaultAsync(u => u.Id == friendId, cancellationToken);
        var removed = user.RemoveFriend(friendId) | (friend?.RemoveFriend(user.Id) ?? false);
        if (removed)
            await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>You can save only posts you can see.</summary>
    public async Task SavePostAsync(string id, string postId, CancellationToken cancellationToken)
    {
        var (user, viewer) = await LoadSelfAsync(id, cancellationToken);
        if (!await db.Posts.Where(PostQueries.VisibleTo(viewer, db)).AnyAsync(p => p.Id == postId, cancellationToken))
            throw new NotFoundException("Post", postId);
        if (user.SavePost(postId, clock.GetUtcNow().UtcDateTime))
            await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UnsavePostAsync(string id, string postId, CancellationToken cancellationToken)
    {
        var (user, _) = await LoadSelfAsync(id, cancellationToken);
        if (user.UnsavePost(postId))
            await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(User User, Viewer Viewer)> LoadSelfAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var user = await db.Users.Include(u => u.Friendships).Include(u => u.SavedPosts)
            .SingleOrDefaultAsync(u => u.Id == id, cancellationToken) ?? throw new NotFoundException("User", id);
        return user.Id == viewer.UserId ? (user, viewer) : throw new ForbiddenException("You can only change your own profile.");
    }
}
