using CmuExplore.Application.Events;
using Microsoft.AspNetCore.Mvc;

namespace CmuExplore.API.Controllers;

[ApiController]
[Route("api/events")]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class EventsController(IEventQueries queries) : ControllerBase
{
    /// <summary>Events the caller may see: newest first, or latest start first with <c>sort=startDate</c>.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<EventDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<IReadOnlyList<EventDto>> List([FromQuery] EventFilter filter, CancellationToken cancellationToken) =>
        queries.ListAsync(filter, cancellationToken);

    [HttpGet("{id}")]
    [ProducesResponseType<EventDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<EventDto> Get(string id, CancellationToken cancellationToken) => queries.GetAsync(id, cancellationToken);
}
