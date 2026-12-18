namespace CmuExplore.Application.Posts;

/// <summary><c>POST /api/posts</c>. The owner is the caller; any <c>owner</c>, <c>likes</c> … sent are ignored.</summary>
public sealed record CreatePostRequest(
    string? Id,
    string? Caption,
    string? HashTagTopic,
    string? Status,
    IReadOnlyList<string>? PhotoPost,
    string? Emoji,
    string? Location,
    string? GroupId,
    // M/D/YYYY; today (Chiang Mai time) when left out.
    string? Date);

/// <summary><c>PATCH /api/posts/{id}</c>: the editable fields. Fields left out (or null) keep their value.</summary>
public sealed record UpdatePostRequest(
    string? Caption,
    string? HashTagTopic,
    string? Status,
    IReadOnlyList<string>? PhotoPost,
    string? Emoji,
    string? Location);

public sealed record AddCommentRequest(string? Text);

public sealed record EditCommentRequest(string? Text);

/// <summary>One entry of <c>PUT /api/posts/{id}/comments</c> (the whole list, as the frontend's <c>setComments</c>).</summary>
public sealed record CommentListItem(string? Id, string? Text);

/// <summary>
/// <c>POST …/shares</c>. <c>participantUid</c>: the user or group the content now shows up for (the frontend's
/// <c>addShare(id, share, participantUid)</c>). The sharer is the caller.
/// </summary>
public sealed record AddShareRequest(string? ShareTo, string? Status, string? ParticipantUid);

/// <summary><c>POST …/reports</c>. The reporter is the caller.</summary>
public sealed record AddReportRequest(string? Id, string? Reason);
