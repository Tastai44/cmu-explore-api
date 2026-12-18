using CmuExplore.Application.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CmuExplore.API.Controllers;

[ApiController]
[Route("api/users")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class UsersController(IUserService users, IUserQueries queries) : ControllerBase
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
}
