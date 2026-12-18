using CmuExplore.Application.Users;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

[ApiController]
[Route("api/users")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class UsersController(IUserService users) : ControllerBase
{
    /// <summary>
    /// Creates the caller's profile on first sign-in (201) or returns it (200), and marks them active. The id and email
    /// come from the token. The frontend's <c>ensureProfile()</c>.
    /// </summary>
    [HttpPut("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> EnsureProfile(
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] EnsureProfileRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await users.EnsureProfileAsync(request ?? new EnsureProfileRequest(), cancellationToken);
        return result.Created ? StatusCode(StatusCodes.Status201Created, result.User) : Ok(result.User);
    }
}
