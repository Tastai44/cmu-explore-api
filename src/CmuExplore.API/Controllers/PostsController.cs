using CmuExplore.Application.Posts;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

[ApiController]
[Route("api/posts")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class PostsController(IPostQueries queries) : ControllerBase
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
}
