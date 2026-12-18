namespace CmuExplore.Application.Posts;

/// <summary>The frontend's <c>Post</c> (src/interface/PostContent.tsx).</summary>
public sealed record PostDto(
    string Id,
    string Caption,
    string HashTagTopic,
    string Status,
    IReadOnlyList<string> PhotoPost,
    IReadOnlyList<LikeDto> Likes,
    string CreateAt,
    // M/D/YYYY
    string Date,
    string? UpdateAt,
    string Emoji,
    IReadOnlyList<CommentDto> Comments,
    string Location,
    string Owner,
    string? GroupName,
    string? GroupId,
    IReadOnlyList<ShareUserDto> ShareUsers,
    // All reports for admins; only the caller's own reports for everyone else.
    IReadOnlyList<PostReportDto> ReportPost,
    string DateCreated,
    IReadOnlyList<string> Participants);

public sealed record LikeDto(string LikeBy, string CreatedAt);

/// <summary>The frontend's <c>Comment</c>.</summary>
public sealed record CommentDto(string Id, string Text, string CreatedAt, string Author, string? UpdateAt);

/// <summary>The frontend's <c>ShareUser</c> (posts and events).</summary>
public sealed record ShareUserDto(string ShareBy, string ShareTo, string Status, string CreatedAt,
    // Not in the frontend interface (extra field): the id to remove this share with.
    string Id);

/// <summary>The frontend's <c>PostReport</c>.</summary>
public sealed record PostReportDto(string Id, string Uid, string PostId, string Reason, string CreateAt);

/// <summary><c>GET /api/posts</c> query parameters (the frontend's <c>PostFilter</c>).</summary>
public sealed record PostFilter
{
    public string? Owner { get; init; }
    /// <summary>Posts shared with (or owned by) this user or group id.</summary>
    public string? Participant { get; init; }
    public string? GroupId { get; init; }
    public string? HashTagTopic { get; init; }
    /// <summary>M/D/YYYY (or YYYY-MM-DD).</summary>
    public string? Date { get; init; }
    public string? DateFrom { get; init; }
    public string? DateTo { get; init; }
}
