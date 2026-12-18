using CmuExplore.Application.Common.Access;
using CmuExplore.Application.Common.Exceptions;
using CmuExplore.Application.Common.Formatting;
using CmuExplore.Application.Common.Interfaces;
using CmuExplore.Domain.Common;
using CmuExplore.Domain.Entities;
using CmuExplore.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CmuExplore.Application.Posts;

public interface IPostCommands
{
    Task<PostDto> CreateAsync(CreatePostRequest request, CancellationToken cancellationToken);
    Task<PostDto> UpdateAsync(string id, UpdatePostRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(string id, CancellationToken cancellationToken);
    Task AddLikeAsync(string id, CancellationToken cancellationToken);
    Task RemoveLikeAsync(string id, string userId, CancellationToken cancellationToken);
    Task<CommentDto> AddCommentAsync(string id, AddCommentRequest request, CancellationToken cancellationToken);
    Task<CommentDto> EditCommentAsync(string id, string commentId, EditCommentRequest request, CancellationToken cancellationToken);
    Task DeleteCommentAsync(string id, string commentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CommentDto>> SetCommentsAsync(string id, IReadOnlyList<CommentListItem> comments, CancellationToken cancellationToken);
    Task<ShareUserDto> AddShareAsync(string id, AddShareRequest request, CancellationToken cancellationToken);
    Task RemoveShareAsync(string id, string shareId, CancellationToken cancellationToken);
    Task<PostReportDto> AddReportAsync(string id, AddReportRequest request, CancellationToken cancellationToken);
    Task RemoveReportAsync(string id, string reportId, CancellationToken cancellationToken);
}

/// <summary>
/// Post writes (BACKEND_PLAN.md §8). You can act on a post only if you can see it (404 otherwise). Only the owner
/// edits it; the owner or an admin deletes it. Only a comment's author edits or deletes it. Reports are removed by
/// admins.
/// </summary>
public sealed class PostCommands(IApplicationDbContext db, IViewerContext viewers, IPostQueries queries, TimeProvider clock)
    : IPostCommands
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<PostDto> CreateAsync(CreatePostRequest request, CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        viewer.RequireProfile();

        var groupId = string.IsNullOrWhiteSpace(request.GroupId) ? null : request.GroupId;
        if (groupId is not null)
        {
            if (!await db.Groups.AnyAsync(g => g.Id == groupId, cancellationToken))
                throw new NotFoundException("Group", groupId);
            if (!viewer.GroupIds.Contains(groupId))
                throw new ForbiddenException("Only members can post in a group.");
        }

        var date = CommunityTime.Today(clock);
        if (!string.IsNullOrWhiteSpace(request.Date) && !ApiFormats.TryParsePostDate(request.Date, out date))
            throw QueryValidation.Invalid("date", "date must be in M/D/YYYY format.");

        var post = Post.Create(Inputs.IdOrNew(request.Id), viewer.UserId, request.Caption ?? "", request.HashTagTopic ?? "",
            Inputs.Enum<Visibility>(request.Status, "status"), date, Now, groupId, request.PhotoPost, request.Emoji, request.Location);
        db.Posts.Add(post);
        await db.SaveChangesAsync(cancellationToken);
        return await queries.GetAsync(post.Id, cancellationToken);
    }

    public async Task<PostDto> UpdateAsync(string id, UpdatePostRequest request, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q, cancellationToken);
        if (post.OwnerId != viewer.UserId)
            throw new ForbiddenException("Only the owner can edit a post.");

        post.Update(request.Caption ?? post.Caption, request.HashTagTopic ?? post.Hashtag,
            request.Status is null ? post.Status : Inputs.Enum<Visibility>(request.Status, "status"),
            request.PhotoPost ?? post.Photos, request.Emoji ?? post.Emoji, request.Location ?? post.Location, Now);
        await db.SaveChangesAsync(cancellationToken);
        return await queries.GetAsync(post.Id, cancellationToken);
    }

    /// <summary>The database removes its likes, comments, shares, reports, notifications and saved-post entries.</summary>
    public async Task DeleteAsync(string id, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q, cancellationToken);
        if (post.OwnerId != viewer.UserId && !viewer.IsAdmin)
            throw new ForbiddenException("Only the owner or an admin can delete a post.");
        db.Posts.Remove(post);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddLikeAsync(string id, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Likes), cancellationToken);
        viewer.RequireProfile();
        if (post.AddLike(viewer.UserId, Now))
            await db.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveLikeAsync(string id, string userId, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Likes), cancellationToken);
        if (userId != viewer.UserId)
            throw new ForbiddenException("You can only remove your own like.");
        if (post.RemoveLike(userId))
            await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CommentDto> AddCommentAsync(string id, AddCommentRequest request, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Comments), cancellationToken);
        viewer.RequireProfile();
        var comment = post.AddComment(EntityId.New(), viewer.UserId, Inputs.Required(request.Text, "text"), Now);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(comment);
    }

    public async Task<CommentDto> EditCommentAsync(string id, string commentId, EditCommentRequest request, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Comments), cancellationToken);
        var comment = post.Comments.SingleOrDefault(c => c.Id == commentId) ?? throw new NotFoundException("Comment", commentId);
        if (comment.AuthorId != viewer.UserId)
            throw new ForbiddenException("Only the author can edit a comment.");
        comment.Edit(Inputs.Required(request.Text, "text"), Now);
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(comment);
    }

    public async Task DeleteCommentAsync(string id, string commentId, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Comments), cancellationToken);
        var comment = post.Comments.SingleOrDefault(c => c.Id == commentId) ?? throw new NotFoundException("Comment", commentId);
        if (comment.AuthorId != viewer.UserId)
            throw new ForbiddenException("Only the author can delete a comment.");
        post.RemoveComment(commentId);
        await db.RemoveFromSourcesAsync([commentId], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// The frontend's <c>setComments</c> sends the whole list after editing or deleting one comment. The server applies
    /// the difference, checking authorship for each change; new comments must use <c>POST …/comments</c>.
    /// </summary>
    public async Task<IReadOnlyList<CommentDto>> SetCommentsAsync(string id, IReadOnlyList<CommentListItem> comments,
        CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Comments), cancellationToken);
        if (comments.Any(c => string.IsNullOrWhiteSpace(c.Id)) || comments.Select(c => c.Id).Distinct().Count() != comments.Count)
            throw QueryValidation.Invalid("comments", "Every comment needs its id, once.");
        var wanted = comments.ToDictionary(c => c.Id!);
        if (wanted.Keys.Any(k => post.Comments.All(c => c.Id != k)))
            throw QueryValidation.Invalid("comments", "Add new comments with POST /api/posts/{id}/comments.");

        var removed = new List<string>();
        foreach (var comment in post.Comments.ToList())
        {
            var keep = wanted.GetValueOrDefault(comment.Id);
            if (keep is not null && (keep.Text is null || keep.Text == comment.Text))
                continue;
            if (comment.AuthorId != viewer.UserId)
                throw new ForbiddenException("Only a comment's author can edit or delete it.");
            if (keep is null)
            {
                post.RemoveComment(comment.Id);
                removed.Add(comment.Id);
            }
            else
            {
                comment.Edit(Inputs.Required(keep.Text, "text"), Now);
            }
        }

        await db.RemoveFromSourcesAsync(removed, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return post.Comments.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id).Select(ToDto).ToList();
    }

    public async Task<ShareUserDto> AddShareAsync(string id, AddShareRequest request, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Shares).Include(p => p.Participants), cancellationToken);
        viewer.RequireProfile();
        var participant = string.IsNullOrWhiteSpace(request.ParticipantUid) ? viewer.UserId : request.ParticipantUid;
        var shareTo = request.ShareTo ?? "";
        Inputs.CheckShareTargets(viewer, participant, shareTo);
        var share = post.AddShare(EntityId.New(), viewer.UserId, shareTo, Inputs.ShareStatus(request.Status), participant, Now);
        await db.SaveChangesAsync(cancellationToken);
        return new ShareUserDto(share.ShareBy, share.ShareTo, share.Status, ApiFormats.Timestamp(share.CreatedAtUtc), share.Id);
    }

    /// <summary>The sharer or the post's owner removes a share; its notification goes with it.</summary>
    public async Task RemoveShareAsync(string id, string shareId, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Shares), cancellationToken);
        var share = post.Shares.SingleOrDefault(s => s.Id == shareId) ?? throw new NotFoundException("Share", shareId);
        if (share.ShareBy != viewer.UserId && post.OwnerId != viewer.UserId)
            throw new ForbiddenException("Only the sharer or the post's owner can remove a share.");
        post.RemoveShare(shareId);
        await db.RemoveFromSourcesAsync([shareId], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PostReportDto> AddReportAsync(string id, AddReportRequest request, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Reports), cancellationToken);
        viewer.RequireProfile();
        var reportId = Inputs.IdOrNew(request.Id);
        if (post.Reports.Any(r => r.Id == reportId))
            throw new ConflictException($"Report '{reportId}' already exists.");
        var report = post.AddReport(reportId, viewer.UserId, Inputs.Required(request.Reason, "reason"), Now);
        await db.SaveChangesAsync(cancellationToken);
        return new PostReportDto(report.Id, report.ReporterId, report.PostId, report.Reason, ApiFormats.Timestamp(report.CreatedAtUtc));
    }

    /// <summary>Admins approve or dismiss a report by removing it (approving also deletes the post).</summary>
    public async Task RemoveReportAsync(string id, string reportId, CancellationToken cancellationToken)
    {
        var (post, viewer) = await LoadAsync(id, q => q.Include(p => p.Reports), cancellationToken);
        if (!viewer.IsAdmin)
            throw new ForbiddenException("Only admins handle reports.");
        if (!post.RemoveReport(reportId))
            throw new NotFoundException("Report", reportId);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Post Post, Viewer Viewer)> LoadAsync(string id, Func<IQueryable<Post>, IQueryable<Post>> include,
        CancellationToken cancellationToken)
    {
        var viewer = await viewers.GetAsync(cancellationToken);
        var post = await include(db.Posts).Where(PostQueries.VisibleTo(viewer, db)).SingleOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException("Post", id);
        return (post, viewer);
    }

    private static CommentDto ToDto(PostComment c) =>
        new(c.Id, c.Text, ApiFormats.Timestamp(c.CreatedAtUtc), c.AuthorId, ApiFormats.Timestamp(c.UpdatedAtUtc));
}
