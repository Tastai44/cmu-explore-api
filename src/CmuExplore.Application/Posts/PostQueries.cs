using System.Linq.Expressions;
using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Formatting;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Posts;

public interface IPostQueries
{
    /// <summary>Posts the caller may see, matching the filter, newest first.</summary>
    Task<IReadOnlyList<PostDto>> ListAsync(PostFilter filter, CancellationToken cancellationToken);

    /// <summary>404 when the post doesn't exist or the caller may not see it.</summary>
    Task<PostDto> GetAsync(string id, CancellationToken cancellationToken);
}

public sealed class PostQueries(IApplicationDbContext db, IViewerContext viewers) : IPostQueries
{
    public async Task<IReadOnlyList<PostDto>> ListAsync(PostFilter filter, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var query = WithChildren(db.Posts).Where(VisibleTo(viewer, db));

        if (!string.IsNullOrWhiteSpace(filter.Owner))
            query = query.Where(p => p.OwnerId == filter.Owner);
        if (!string.IsNullOrWhiteSpace(filter.Participant))
            query = query.Where(p => p.Participants.Any(x => x.ParticipantId == filter.Participant));
        if (!string.IsNullOrWhiteSpace(filter.GroupId))
            query = query.Where(p => p.GroupId == filter.GroupId);
        if (!string.IsNullOrWhiteSpace(filter.HashTagTopic))
            query = query.Where(p => p.Hashtag == filter.HashTagTopic);
        if (ParseDate(filter.Date, "date") is { } day)
            query = query.Where(p => p.PostDate == day);
        if (ParseDate(filter.DateFrom, "dateFrom") is { } from)
            query = query.Where(p => p.PostDate >= from);
        if (ParseDate(filter.DateTo, "dateTo") is { } to)
            query = query.Where(p => p.PostDate <= to);

        var posts = await query.OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Id).ToListAsync(cancellationToken);
        return await MapAsync(posts, viewer, cancellationToken);
    }

    public async Task<PostDto> GetAsync(string id, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var post = await WithChildren(db.Posts).Where(VisibleTo(viewer, db)).SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException("Post", id);
        return (await MapAsync([post], viewer, cancellationToken))[0];
    }

    /// <summary>
    /// The frontend's <c>canSeePost</c>, on the server (BACKEND_PLAN.md §8): the owner always; everyone for Public;
    /// the owner's friends for Friend; nobody else for Private. A group post is visible to the group's members, and
    /// to others only when the group is public and the post's own status allows it. Admins see everything (reports).
    /// </summary>
    public static Expression<Func<Post, bool>> VisibleTo(Viewer viewer, IApplicationDbContext db)
    {
        if (viewer.IsAdmin)
            return _ => true;
        var (userId, friends, groups) = (viewer.UserId, viewer.FriendIds.ToList(), viewer.GroupIds.ToList());
        var publicGroups = db.Groups.Where(g => g.Status == GroupPrivacy.Public).Select(g => g.Id);
        return p =>
            p.OwnerId == userId ||
            (p.GroupId != null && groups.Contains(p.GroupId)) ||
            ((p.GroupId == null || publicGroups.Contains(p.GroupId)) &&
             (p.Status == Visibility.Public || (p.Status == Visibility.Friend && friends.Contains(p.OwnerId))));
    }

    private static IQueryable<Post> WithChildren(IQueryable<Post> posts) => posts.AsNoTracking()
        .Include(p => p.Likes)
        .Include(p => p.Comments)
        .Include(p => p.Shares)
        .Include(p => p.Reports)
        .Include(p => p.Participants);

    private static DateOnly? ParseDate(string? value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        return ApiFormats.TryParsePostDate(value, out var date)
            ? date
            : throw QueryValidation.Invalid(parameter, $"'{value}' is not a date in M/D/YYYY format.");
    }

    private async Task<IReadOnlyList<PostDto>> MapAsync(IReadOnlyList<Post> posts, Viewer viewer, CancellationToken cancellationToken)
    {
        var groupIds = posts.Where(p => p.GroupId != null).Select(p => p.GroupId!).Distinct().ToList();
        var groupNames = groupIds.Count == 0
            ? new Dictionary<string, string>()
            : await db.Groups.AsNoTracking().Where(g => groupIds.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Name, cancellationToken);
        return posts.Select(p => p.ToDto(viewer, p.GroupId is null ? null : groupNames.GetValueOrDefault(p.GroupId))).ToList();
    }
}

public static class PostMappings
{
    public static PostDto ToDto(this Post post, Viewer viewer, string? groupName) => new(
        Id: post.Id,
        Caption: post.Caption,
        HashTagTopic: post.Hashtag,
        Status: post.Status.ToString(),
        PhotoPost: post.Photos,
        Likes: post.Likes.OrderBy(l => l.CreatedAtUtc).Select(l => new LikeDto(l.UserId, ApiFormats.Timestamp(l.CreatedAtUtc))).ToList(),
        CreateAt: ApiFormats.Timestamp(post.CreatedAtUtc),
        Date: ApiFormats.PostDate(post.PostDate),
        UpdateAt: ApiFormats.Timestamp(post.UpdatedAtUtc),
        Emoji: post.Emoji,
        Comments: post.Comments.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id)
            .Select(c => new CommentDto(c.Id, c.Text, ApiFormats.Timestamp(c.CreatedAtUtc), c.AuthorId, ApiFormats.Timestamp(c.UpdatedAtUtc)))
            .ToList(),
        Location: post.Location,
        Owner: post.OwnerId,
        GroupName: groupName,
        GroupId: post.GroupId,
        ShareUsers: post.Shares.OrderBy(s => s.CreatedAtUtc)
            .Select(s => new ShareUserDto(s.ShareBy, s.ShareTo, s.Status, ApiFormats.Timestamp(s.CreatedAtUtc), s.Id)).ToList(),
        ReportPost: post.Reports.Where(r => viewer.IsAdmin || r.ReporterId == viewer.UserId).OrderBy(r => r.CreatedAtUtc)
            .Select(r => new PostReportDto(r.Id, r.ReporterId, r.PostId, r.Reason, ApiFormats.Timestamp(r.CreatedAtUtc))).ToList(),
        DateCreated: ApiFormats.Timestamp(post.CreatedAtUtc),
        Participants: post.Participants.Select(p => p.ParticipantId).ToList());
}
