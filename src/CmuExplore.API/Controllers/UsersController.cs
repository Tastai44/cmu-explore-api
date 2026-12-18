using CmuExplore.Application.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CmuExplore.API.Controllers;

/// <summary>Profiles. You change only your own profile, friends and saved posts.</summary>
[ApiController]
[Route("api/users")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class UsersController(IUserService users, IUserQueries queries, IUserCommands commands) : ControllerBase
{
    /// <summary>Profiles. <c>uids</c> limits the list (comma-separated or repeated); <c>sort=firstName_desc</c>.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<UserDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<UserDto>> List([FromQuery] UserFilter filter, CancellationToken cancellationToken) =>
        queries.ListAsync(filter, cancellationToken);

    [HttpGet("{id}")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UserDto> Get(string id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);

    /// <summary>
    /// Creates the caller's profile on first sign-in (201) or returns it (200), and marks them active. The id and email
    /// come from the token. The frontend's <c>ensureProfile()</c>.
    /// </summary>
    [HttpPut("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> EnsureProfile(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] EnsureProfileRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await users.EnsureProfileAsync(request ?? new EnsureProfileRequest(), cancellationToken);
        return result.Created ? StatusCode(StatusCodes.Status201Created, result.User) : Ok(result.User);
    }

    /// <summary>
    /// Your own profile only. Editable: username, firstName, lastName, aboutMe, faculty, instagram, year, profilePhoto,
    /// coverPhoto, isActive. uid, email and userRole are never changed.
    /// </summary>
    [HttpPatch("{id}")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<UserDto> Update(string id, UpdateProfileRequest request, CancellationToken cancellationToken) =>
        commands.UpdateAsync(id, request, cancellationToken);

    /// <summary>Adds the friendship on both sides.</summary>
    [HttpPost("{id}/friends")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> AddFriend(string id, AddFriendRequest request, CancellationToken cancellationToken)
    {
        await commands.AddFriendAsync(id, request, cancellationToken);
        return NoContent();
    }

    /// <summary>Removes the friendship on both sides.</summary>
    [HttpDelete("{id}/friends/{friendId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RemoveFriend(string id, string friendId, CancellationToken cancellationToken)
    {
        await commands.RemoveFriendAsync(id, friendId, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id}/saved-posts/{postId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SavePost(string id, string postId, CancellationToken cancellationToken)
    {
        await commands.SavePostAsync(id, postId, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id}/saved-posts/{postId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UnsavePost(string id, string postId, CancellationToken cancellationToken)
    {
        await commands.UnsavePostAsync(id, postId, cancellationToken);
        return NoContent();
    }
}
