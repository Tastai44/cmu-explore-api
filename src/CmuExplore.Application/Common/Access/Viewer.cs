using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Common.Access;

/// <summary>Who is asking, with what visibility rules need: their friends, their groups and whether they're an admin.</summary>
public sealed record Viewer(string UserId, bool IsAdmin, IReadOnlyCollection<string> FriendIds, IReadOnlyCollection<string> GroupIds,
    bool HasProfile = true)
{
    public bool IsFriendOf(string userId) => FriendIds.Contains(userId);

    /// <summary>Content needs an author: a caller who hasn't called <c>PUT /api/users/me</c> yet can't write.</summary>
    public void RequireProfile()
    {
        if (!HasProfile)
            throw new Exceptions.ForbiddenException("Create your profile first (PUT /api/users/me).");
    }
}

public interface IViewerContext
{
    /// <summary>The signed-in caller (401 if anonymous). Loaded once per request.</summary>
    Task<Viewer> GetAsync(CancellationToken cancellationToken);
}

public sealed class ViewerContext(IApplicationDbContext db, ICurrentUser currentUser) : IViewerContext
{
    private Viewer? _viewer;

    public async Task<Viewer> GetAsync(CancellationToken cancellationToken)
    {
        if (_viewer is not null)
            return _viewer;

        var userId = currentUser.RequireUserId();
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { IsAdmin = u.Role == UserRole.Admin, Friends = u.Friendships.Select(f => f.FriendId).ToList() })
            .SingleOrDefaultAsync(cancellationToken);
        var groupIds = await db.Groups.AsNoTracking()
            .Where(g => g.Members.Any(m => m.UserId == userId))
            .Select(g => g.Id)
            .ToListAsync(cancellationToken);

        // A caller without a profile yet (before PUT /api/users/me) sees what any stranger sees.
        return _viewer = new Viewer(userId, user?.IsAdmin ?? false, user?.Friends ?? [], groupIds, HasProfile: user is not null);
    }
}
