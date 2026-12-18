using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Users;

/// <summary><c>GET /api/users</c> query parameters (the frontend's <c>UserFilter</c>).</summary>
public sealed record UserFilter
{
    /// <summary>Only these users: <c>uids=a,b</c> or <c>uids=a&amp;uids=b</c>.</summary>
    public string[]? Uids { get; init; }
    public string? ExcludeUid { get; init; }
    /// <summary>"firstName_desc", or empty for the default order.</summary>
    public string? Sort { get; init; }
}

public interface IUserQueries
{
    Task<IReadOnlyList<UserDto>> ListAsync(UserFilter filter, CancellationToken cancellationToken);
    Task<UserDto> GetAsync(string id, CancellationToken cancellationToken);
}

/// <summary>Profiles are visible to every signed-in user; email and saved posts only as <see cref="UserMappings"/> allows.</summary>
public sealed class UserQueries(IApplicationDbContext db, IViewerContext viewers) : IUserQueries
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(UserFilter filter, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = db.Users.AsNoTracking().Include(u => u.Friendships).Include(u => u.SavedPosts).AsQueryable();

        var uids = QueryValidation.SplitList(filter.Uids);
        if (filter.Uids is not null)
            query = query.Where(u => uids.Contains(u.Id));
        if (!string.IsNullOrWhiteSpace(filter.ExcludeUid))
            query = query.Where(u => u.Id != filter.ExcludeUid);

        query = filter.Sort switch
        {
            null or "" => query.OrderBy(u => u.CreatedAtUtc).ThenBy(u => u.Id),
            "firstName_desc" => query.OrderByDescending(u => u.FirstName).ThenBy(u => u.Id),
            _ => throw QueryValidation.Invalid("sort", "sort must be 'firstName_desc' or empty."),
        };

        return (await query.ToListAsync(cancellationToken)).Select(u => u.ToDto(viewer.UserId, viewer.IsAdmin)).ToList();
    }

    public async Task<UserDto> GetAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var user = await db.Users.AsNoTracking().Include(u => u.Friendships).Include(u => u.SavedPosts)
            .SingleOrDefaultAsync(u => u.Id == id, cancellationToken) ?? throw new NotFoundException("User", id);
        return user.ToDto(viewer.UserId, viewer.IsAdmin);
    }
}
