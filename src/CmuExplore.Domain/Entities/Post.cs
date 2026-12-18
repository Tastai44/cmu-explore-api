using CmuExplore.Domain.Common;
using CmuExplore.Domain.Enums;

namespace CmuExplore.Domain.Entities;

/// <summary>A post (the frontend's <c>Post</c>), optionally inside a group. Likes, comments, shares, reports and
/// participants belong to it and are deleted with it.</summary>
public class Post
{
    public string Id { get; private set; } = null!;
    public string OwnerId { get; private set; } = null!;
    public string? GroupId { get; private set; }
    public string Caption { get; private set; } = "";
    /// <summary>Stored with its '#', as the frontend does (<c>hashTagTopic</c>).</summary>
    public string Hashtag { get; private set; } = "";
    public Visibility Status { get; private set; }
    /// <summary>File names (<c>photoPost</c>).</summary>
    public string[] Photos { get; private set; } = [];
    public string Emoji { get; private set; } = "";
    public string Location { get; private set; } = "";
    /// <summary>The calendar day the post was made, in the poster's time zone (the frontend's <c>date</c>, M/D/YYYY).</summary>
    public DateOnly PostDate { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? UpdatedAtUtc { get; private set; }

    private readonly List<PostLike> _likes = [];
    public IReadOnlyCollection<PostLike> Likes => _likes;
    private readonly List<PostComment> _comments = [];
    public IReadOnlyCollection<PostComment> Comments => _comments;
    private readonly List<PostShare> _shares = [];
    public IReadOnlyCollection<PostShare> Shares => _shares;
    private readonly List<PostReport> _reports = [];
    public IReadOnlyCollection<PostReport> Reports => _reports;
    private readonly List<PostParticipant> _participants = [];
    /// <summary>The owner plus everyone the post was shared with.</summary>
    public IReadOnlyCollection<PostParticipant> Participants => _participants;

    private Post() { } // EF Core

    public static Post Create(string id, string ownerId, string caption, string hashtag, Visibility status,
        DateOnly postDate, DateTime createdAtUtc, string? groupId = null, IEnumerable<string>? photos = null,
        string? emoji = null, string? location = null)
    {
        var post = new Post
        {
            Id = Guard.Id(id, nameof(Id)),
            OwnerId = Guard.Id(ownerId, nameof(OwnerId)),
            GroupId = Guard.OptionalId(groupId, nameof(GroupId)),
            PostDate = postDate,
            CreatedAtUtc = Guard.Utc(createdAtUtc),
        };
        post.Apply(caption, hashtag, status, photos, emoji, location);
        post._participants.Add(new PostParticipant(post.Id, post.OwnerId));
        return post;
    }

    public void Update(string caption, string hashtag, Visibility status, IEnumerable<string>? photos, string? emoji,
        string? location, DateTime atUtc)
    {
        Apply(caption, hashtag, status, photos, emoji, location);
        UpdatedAtUtc = Guard.Utc(atUtc);
    }

    private void Apply(string caption, string hashtag, Visibility status, IEnumerable<string>? photos, string? emoji,
        string? location)
    {
        Caption = Guard.Text(caption, nameof(Caption), Limits.LongText);
        Hashtag = Guard.Text(hashtag, nameof(Hashtag), Limits.ShortText);
        Status = Guard.DefinedEnum(status, nameof(Status));
        Photos = Guard.FileNames(photos, nameof(Photos));
        Emoji = Guard.Text(emoji, nameof(Emoji), Limits.Emoji);
        Location = Guard.Text(location, nameof(Location), Limits.Location);
    }

    /// <summary>One like per user; a second like is a no-op (false).</summary>
    public bool AddLike(string userId, DateTime atUtc)
    {
        if (_likes.Any(l => l.UserId == userId))
            return false;
        _likes.Add(new PostLike(Id, Guard.Id(userId, nameof(PostLike.UserId)), Guard.Utc(atUtc)));
        return true;
    }

    public bool RemoveLike(string userId) => _likes.RemoveAll(l => l.UserId == userId) > 0;

    public PostComment AddComment(string id, string authorId, string text, DateTime atUtc)
    {
        var comment = new PostComment(Guard.Id(id, "Comment id"), Id, Guard.Id(authorId, nameof(PostComment.AuthorId)),
            Guard.Required(text, nameof(PostComment.Text), Limits.LongText), Guard.Utc(atUtc));
        _comments.Add(comment);
        return comment;
    }

    public bool RemoveComment(string commentId) => _comments.RemoveAll(c => c.Id == commentId) > 0;

    /// <summary>Records a share and makes <paramref name="participantId"/> a participant (no duplicates).</summary>
    public PostShare AddShare(string id, string shareBy, string shareTo, string status, string participantId, DateTime atUtc)
    {
        var share = new PostShare(Guard.Id(id, "Share id"), Id, Guard.Id(shareBy, nameof(PostShare.ShareBy)),
            Guard.Text(shareTo, nameof(PostShare.ShareTo), EntityId.MaxLength),
            Guard.Text(status, nameof(PostShare.Status), Limits.Status), Guard.Utc(atUtc));
        _shares.Add(share);
        AddParticipant(participantId);
        return share;
    }

    public PostReport AddReport(string id, string reporterId, string reason, DateTime atUtc)
    {
        var report = new PostReport(Guard.Id(id, "Report id"), Id, Guard.Id(reporterId, nameof(PostReport.ReporterId)),
            Guard.Text(reason, nameof(PostReport.Reason), Limits.LongText), Guard.Utc(atUtc));
        _reports.Add(report);
        return report;
    }

    public bool RemoveReport(string reportId) => _reports.RemoveAll(r => r.Id == reportId) > 0;

    /// <summary>Removes one share entry. The participant it added stays, as in the frontend.</summary>
    public bool RemoveShare(string shareId) => _shares.RemoveAll(s => s.Id == shareId) > 0;

    /// <summary>A user or a group the post was shared with (the frontend puts group ids here too).</summary>
    public void AddParticipant(string participantId)
    {
        if (!_participants.Any(p => p.ParticipantId == participantId))
            _participants.Add(new PostParticipant(Id, Guard.Id(participantId, nameof(PostParticipant.ParticipantId))));
    }
}

public class PostLike(string postId, string userId, DateTime createdAtUtc)
{
    public string PostId { get; private set; } = postId;
    public string UserId { get; private set; } = userId;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}

public class PostComment(string id, string postId, string authorId, string text, DateTime createdAtUtc)
{
    public string Id { get; private set; } = id;
    public string PostId { get; private set; } = postId;
    public string AuthorId { get; private set; } = authorId;
    public string Text { get; private set; } = text;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
    public DateTime? UpdatedAtUtc { get; private set; }

    public void Edit(string text, DateTime atUtc)
    {
        Text = Guard.Required(text, nameof(Text), Limits.LongText);
        UpdatedAtUtc = Guard.Utc(atUtc);
    }
}

/// <summary>
/// The frontend's <c>ShareUser</c>. <see cref="ShareTo"/> is a user id, a group id (status "Group") or "" (a public
/// share), so it isn't a foreign key.
/// </summary>
public class PostShare(string id, string postId, string shareBy, string shareTo, string status, DateTime createdAtUtc)
{
    public string Id { get; private set; } = id;
    public string PostId { get; private set; } = postId;
    public string ShareBy { get; private set; } = shareBy;
    public string ShareTo { get; private set; } = shareTo;
    public string Status { get; private set; } = status;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}

public class PostReport(string id, string postId, string reporterId, string reason, DateTime createdAtUtc)
{
    public string Id { get; private set; } = id;
    public string PostId { get; private set; } = postId;
    public string ReporterId { get; private set; } = reporterId;
    public string Reason { get; private set; } = reason;
    public DateTime CreatedAtUtc { get; private set; } = createdAtUtc;
}

/// <summary>The frontend's <c>participants</c> entry: the owner, or a user or group id the post was shared with.</summary>
public class PostParticipant(string postId, string participantId)
{
    public string PostId { get; private set; } = postId;
    public string ParticipantId { get; private set; } = participantId;
}
