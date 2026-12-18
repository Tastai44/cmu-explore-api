using CmuExplore.Application.Posts;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

/// <summary>
/// Posts. Writes follow BACKEND_PLAN.md §8: owners edit, owners or admins delete, only a comment's author changes it,
/// admins remove reports. A post the caller can't see is 404 for every route.
/// </summary>
[ApiController]
[Route("api/posts")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class PostsController(IPostQueries queries, IPostCommands commands) : ControllerBase
{
    /// <summary>Posts the caller may see, newest first. Dates are M/D/YYYY; dateFrom/dateTo are inclusive.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PostDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<PostDto>> List([FromQuery] PostFilter filter, CancellationToken cancellationToken) =>
        queries.ListAsync(filter, cancellationToken);

    /// <summary>404 when the post doesn't exist or the caller may not see it.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType<PostDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PostDto> Get(string id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);

    /// <summary>Creates a post owned by the caller. A client id is kept when well-formed and unused (409 if taken).</summary>
    [HttpPost]
    [ProducesResponseType<PostDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PostDto>> Create(CreatePostRequest request, CancellationToken cancellationToken)
    {
        var post = await commands.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = post.Id }, post);
    }

    /// <summary>Owner only. Editable: caption, hashTagTopic, status, photoPost, emoji, location; other fields are ignored.</summary>
    [HttpPatch("{id}")]
    [ProducesResponseType<PostDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PostDto> Update(string id, UpdatePostRequest request, CancellationToken cancellationToken) =>
        commands.UpdateAsync(id, request, cancellationToken);

    /// <summary>Owner or admin. Also removes its notifications and every saved-post entry.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await commands.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>The caller likes the post (once; a repeat is a no-op). Any <c>likeBy</c> sent is ignored.</summary>
    [HttpPost("{id}/likes")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> AddLike(string id, CancellationToken cancellationToken)
    {
        await commands.AddLikeAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes the caller's own like (403 for anyone else's).</summary>
    [HttpDelete("{id}/likes/{uid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveLike(string id, string uid, CancellationToken cancellationToken)
    {
        await commands.RemoveLikeAsync(id, uid, cancellationToken);
        return NoContent();
    }

    /// <summary>Adds a comment by the caller. Any <c>author</c> sent is ignored.</summary>
    [HttpPost("{id}/comments")]
    [ProducesResponseType<CommentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CommentDto>> AddComment(string id, AddCommentRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await commands.AddCommentAsync(id, request, cancellationToken));

    /// <summary>
    /// The whole comment list (the frontend's <c>setComments</c>): the server applies the edits and deletions in it,
    /// each by the comment's author only (403 otherwise). New comments go through <c>POST</c>.
    /// </summary>
    [HttpPut("{id}/comments")]
    [ProducesResponseType<IReadOnlyList<CommentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<IReadOnlyList<CommentDto>> SetComments(string id, IReadOnlyList<CommentListItem> comments,
        CancellationToken cancellationToken) => commands.SetCommentsAsync(id, comments, cancellationToken);

    [HttpPatch("{id}/comments/{commentId}")]
    [ProducesResponseType<CommentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<CommentDto> EditComment(string id, string commentId, EditCommentRequest request, CancellationToken cancellationToken) =>
        commands.EditCommentAsync(id, commentId, request, cancellationToken);

    /// <summary>Author only. Also removes the notification the comment created.</summary>
    [HttpDelete("{id}/comments/{commentId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeleteComment(string id, string commentId, CancellationToken cancellationToken)
    {
        await commands.DeleteCommentAsync(id, commentId, cancellationToken);
        return NoContent();
    }

    /// <summary>The caller shares the post to themselves, a friend or one of their groups.</summary>
    [HttpPost("{id}/shares")]
    [ProducesResponseType<ShareUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ShareUserDto>> AddShare(string id, AddShareRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await commands.AddShareAsync(id, request, cancellationToken));

    /// <summary>The sharer or the post's owner. Also removes the share's notification.</summary>
    [HttpDelete("{id}/shares/{shareId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveShare(string id, string shareId, CancellationToken cancellationToken)
    {
        await commands.RemoveShareAsync(id, shareId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/reports")]
    [ProducesResponseType<PostReportDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PostReportDto>> AddReport(string id, AddReportRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await commands.AddReportAsync(id, request, cancellationToken));

    /// <summary>Admins only: approve or dismiss a report by removing it.</summary>
    [HttpDelete("{id}/reports/{reportId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveReport(string id, string reportId, CancellationToken cancellationToken)
    {
        await commands.RemoveReportAsync(id, reportId, cancellationToken);
        return NoContent();
    }
}
